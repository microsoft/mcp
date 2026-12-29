// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Security;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.ActivityLog;

public sealed class MonitorServiceActivityLogTests
{
    private const string SubscriptionId = "11111111-1111-1111-1111-111111111111";

    [Theory]
    [InlineData(AzureCloudConfiguration.AzureCloud.AzurePublicCloud, "https://management.azure.com")]
    [InlineData(AzureCloudConfiguration.AzureCloud.AzureChinaCloud, "https://management.chinacloudapi.cn")]
    [InlineData(AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud, "https://management.usgovcloudapi.net")]
    public async Task ListActivityLogs_AllowsConfiguredCloudNextLink(
        AzureCloudConfiguration.AzureCloud cloudType,
        string armOrigin)
    {
        string nextLink = $"{armOrigin}/subscriptions/{SubscriptionId}/providers/Microsoft.Insights/eventtypes/management/values?api-version=2017-03-01-preview&$skiptoken=page2";
        int callCount = 0;
        var handler = new RecordingHttpMessageHandler(_ =>
        {
            callCount++;
            return callCount == 1
                ? CreateActivityLogResponse("page1", nextLink)
                : CreateActivityLogResponse("page2");
        });
        using var client = new HttpClient(handler);
        var service = CreateService(cloudType, client);

        var logs = await service.ListActivityLogs(
            SubscriptionId,
            "vm1",
            "rg1",
            "Microsoft.Compute/virtualMachines",
            hours: 24,
            eventLevel: null,
            top: 10,
            tenant: null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, logs.Count);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.Equal(nextLink, handler.RequestUris[1].AbsoluteUri);
        Assert.All(handler.AuthorizationHeaders, h => Assert.Equal("Bearer test-token", h));
    }

    [Theory]
    [InlineData("https://untrusted.example/collect")]
    [InlineData("http://management.azure.com/subscriptions/11111111-1111-1111-1111-111111111111/providers/Microsoft.Insights/eventtypes/management/values")]
    [InlineData("https://management.chinacloudapi.cn/subscriptions/11111111-1111-1111-1111-111111111111/providers/Microsoft.Insights/eventtypes/management/values")]
    [InlineData("https://management.usgovcloudapi.net/subscriptions/11111111-1111-1111-1111-111111111111/providers/Microsoft.Insights/eventtypes/management/values")]
    [InlineData("not-an-absolute-url")]
    public async Task ListActivityLogs_RejectsUnsafeNextLinkBeforeSendingSecondRequest(string nextLink)
    {
        var handler = new RecordingHttpMessageHandler(_ => CreateActivityLogResponse("page1", nextLink));
        using var client = new HttpClient(handler);
        var service = CreateService(AzureCloudConfiguration.AzureCloud.AzurePublicCloud, client);

        await Assert.ThrowsAsync<SecurityException>(() =>
            service.ListActivityLogs(
                SubscriptionId,
                "vm1",
                "rg1",
                "Microsoft.Compute/virtualMachines",
                hours: 24,
                eventLevel: null,
                top: 10,
                tenant: null,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task ListActivityLogs_EscapesSingleQuotesInODataResourceIdFilter()
    {
        var handler = new RecordingHttpMessageHandler(_ => CreateActivityLogResponse("page1"));
        using var client = new HttpClient(handler);
        var service = CreateService(AzureCloudConfiguration.AzureCloud.AzurePublicCloud, client);

        const string resourceName = "vm' or resourceGroupName eq 'other";
        await service.ListActivityLogs(
            SubscriptionId,
            resourceName,
            "rg1",
            "Microsoft.Compute/virtualMachines",
            hours: 24,
            eventLevel: null,
            top: 10,
            tenant: null,
            cancellationToken: TestContext.Current.CancellationToken);

        Uri requestUri = Assert.Single(handler.RequestUris);
        string decodedQuery = Uri.UnescapeDataString(requestUri.Query);
        Assert.Contains(
            $"resourceId eq '/subscriptions/{SubscriptionId}/resourceGroups/rg1/providers/Microsoft.Compute/virtualMachines/vm'' or resourceGroupName eq ''other'",
            decodedQuery,
            StringComparison.Ordinal);
    }

    private static MonitorService CreateService(AzureCloudConfiguration.AzureCloud cloudType, HttpClient client)
    {
        ArmEnvironment armEnvironment = cloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud => ArmEnvironment.AzurePublicCloud,
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud => ArmEnvironment.AzureChina,
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud => ArmEnvironment.AzureGovernment,
            _ => throw new ArgumentOutOfRangeException(nameof(cloudType))
        };

        IAzureService azureService = AzureServiceTestHelpers.CreateAzureService(armEnvironment: armEnvironment);
        azureService.CloudConfiguration.CloudType.Returns(cloudType);
        TokenCredential credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(credential);
        azureService.GetClient().Returns(client);

        IResourceResolverService resolver = Substitute.For<IResourceResolverService>();
        resolver.ResolveResourceIdAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => new ResourceIdentifier(
                $"/subscriptions/{call.ArgAt<string>(0)}/resourceGroups/{call.ArgAt<string?>(1)}/providers/{call.ArgAt<string?>(2)}/{call.ArgAt<string>(3)}"));

        return new MonitorService(azureService, resolver, NullLogger<MonitorService>.Instance);
    }

    private static HttpResponseMessage CreateActivityLogResponse(string description, string? nextLink = null)
    {
        var payload = new JsonObject
        {
            ["value"] = new JsonArray(new JsonObject
            {
                ["description"] = description,
                ["resourceId"] = $"/subscriptions/{SubscriptionId}/resourceGroups/rg1/providers/Microsoft.Compute/virtualMachines/vm1",
                ["operationName"] = new JsonObject
                {
                    ["value"] = "Microsoft.Compute/virtualMachines/write",
                    ["localizedValue"] = "Create or Update Virtual Machine"
                },
                ["level"] = "Informational",
                ["eventTimestamp"] = "2026-01-01T00:00:00Z",
                ["properties"] = new JsonObject()
            })
        };
        if (nextLink is not null)
        {
            payload["nextLink"] = nextLink;
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload.ToJsonString())
        };
    }

    private sealed class RecordingHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<Uri> RequestUris { get; } = [];
        public List<string?> AuthorizationHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri!);
            AuthorizationHeaders.Add(request.Headers.Authorization?.ToString());
            return Task.FromResult(responder(request));
        }
    }
}
