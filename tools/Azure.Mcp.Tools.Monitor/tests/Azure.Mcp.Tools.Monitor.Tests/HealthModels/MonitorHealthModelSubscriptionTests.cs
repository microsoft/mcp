// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class MonitorHealthModelSubscriptionTests
{
    private const string SubscriptionId = "11111111-1111-1111-1111-111111111111";
    private const string SubscriptionName = "my-subscription";
    private const string ResourceGroup = "rg";
    private const string Model = "hm";

    // A caller with a role on the resource group only cannot read the subscription itself. Whether the subscription is given as an ID
    // or as a name, it is used for the IDs of the requests and is never read.
    [Theory]
    [InlineData("list", SubscriptionId)]
    [InlineData("list", SubscriptionName)]
    [InlineData("list in resource group", SubscriptionId)]
    [InlineData("list in resource group", SubscriptionName)]
    [InlineData("get", SubscriptionId)]
    [InlineData("get", SubscriptionName)]
    [InlineData("inspect", SubscriptionId)]
    [InlineData("inspect", SubscriptionName)]
    [InlineData("build", SubscriptionId)]
    [InlineData("build", SubscriptionName)]
    public async Task Operations_NeverReadTheSubscription(string operation, string subscription)
    {
        var (azureService, paths) = CreateFixture();
        var cancellationToken = TestContext.Current.CancellationToken;
        var healthModels = new MonitorHealthModelService(azureService, NullLogger<MonitorHealthModelService>.Instance);

        Task call = operation switch
        {
            "list" => healthModels.ListHealthModels(subscription, null, null, cancellationToken),
            "list in resource group" => healthModels.ListHealthModels(subscription, ResourceGroup, null, cancellationToken),
            "get" => healthModels.GetHealthModel(subscription, ResourceGroup, Model, null, cancellationToken),
            "inspect" => healthModels.InspectHealthModel(
                subscription, ResourceGroup, Model, new HealthModelInspectRequest("web", null, null, [], null, null, null, 10, 0), null, cancellationToken),
            "build" => new MonitorHealthModelBuildService(azureService).BuildHealthModel(
                subscription, ResourceGroup, Model, """{"delete":{"entities":["gone"]}}""", null, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };
        await call;

        _ = azureService.DidNotReceiveWithAnyArgs().GetSubscription(default!, default, cancellationToken);
        Assert.NotEmpty(paths);
        Assert.All(paths, path => Assert.StartsWith($"/subscriptions/{SubscriptionId}/", path, StringComparison.OrdinalIgnoreCase));
    }

    private static (IAzureService AzureService, List<string> Paths) CreateFixture()
    {
        var paths = new List<string>();
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        AzureServiceTestHelpers.ConfigureArmClientOptions(
            azureService,
            new HttpClient(new StubHandler(request =>
            {
                lock (paths)
                {
                    paths.Add(request.RequestUri!.AbsolutePath);
                }
                return Respond(request.RequestUri!.AbsolutePath);
            })),
            ArmEnvironment.AzurePublicCloud);

        azureService.IsSubscriptionId(Arg.Any<string>()).Returns(call => Guid.TryParse(call.Arg<string>(), out _));
        azureService.GetSubscriptionIdByName(SubscriptionName, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(SubscriptionId);
        azureService.ResolveTenantIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call => call.ArgAt<string>(0));

        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AccessToken>(new AccessToken("token", DateTimeOffset.UtcNow.AddHours(1))));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        return (azureService, paths);
    }

    // The responses the operations above need, and a 404 for anything else, which a delete counts as done.
    private static HttpResponseMessage Respond(string path)
    {
        var (status, body) = path.TrimEnd('/') switch
        {
            var p when p.EndsWith($"/resourceGroups/{ResourceGroup}", StringComparison.OrdinalIgnoreCase) =>
                (HttpStatusCode.OK, $$"""{"id":"/subscriptions/{{SubscriptionId}}/resourceGroups/{{ResourceGroup}}","name":"{{ResourceGroup}}","location":"westus"}"""),
            var p when p.EndsWith("/healthmodels", StringComparison.OrdinalIgnoreCase) =>
                (HttpStatusCode.OK, """{"value":[]}"""),
            var p when p.EndsWith($"/healthmodels/{Model}", StringComparison.OrdinalIgnoreCase) =>
                (HttpStatusCode.OK, $$$"""{"id":"/subscriptions/{{{SubscriptionId}}}/resourceGroups/{{{ResourceGroup}}}/providers/Microsoft.CloudHealth/healthmodels/{{{Model}}}","name":"{{{Model}}}","location":"westus","properties":{"provisioningState":"Succeeded"}}"""),
            var p when p.EndsWith("/entities/web", StringComparison.OrdinalIgnoreCase) =>
                (HttpStatusCode.OK, $$$"""{"id":"/subscriptions/{{{SubscriptionId}}}/resourceGroups/{{{ResourceGroup}}}/providers/Microsoft.CloudHealth/healthmodels/{{{Model}}}/entities/web","name":"web","properties":{"displayName":"Web"}}"""),
            _ => (HttpStatusCode.NotFound, """{"error":{"code":"NotFound","message":"not found"}}"""),
        };
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
