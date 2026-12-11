// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelListCommandTests : SubscriptionCommandUnitTestsBase<HealthModelListCommand, IMonitorHealthModelService>
{
    private const string TestSubscription = "sub123";
    private const string TestResourceGroup = "rg1";

    [Fact]
    public async Task ExecuteAsync_ReturnsLeanSummaries_WhenTheyExist()
    {
        List<HealthModelSummary> summaries =
        [
            new() { Id = "/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.CloudHealth/healthmodels/hm-one", Name = "hm-one", ResourceGroup = "rg1", Location = "eastus2", ProvisioningState = "Succeeded" },
            new() { Id = "/subscriptions/sub123/resourceGroups/rg2/providers/Microsoft.CloudHealth/healthmodels/hm-two", Name = "hm-two", ResourceGroup = "rg2", Location = "westus2", ProvisioningState = "Provisioning" },
        ];
        Service.ListHealthModels(TestSubscription, Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(summaries);

        var response = await ExecuteCommandAsync("--subscription", TestSubscription);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelListCommandResult);
        Assert.Equal(2, result.HealthModels.Count);
        Assert.Equal("hm-one", result.HealthModels[0].Name);
        Assert.Equal("rg1", result.HealthModels[0].ResourceGroup);
        Assert.Equal("eastus2", result.HealthModels[0].Location);
        Assert.Equal("Succeeded", result.HealthModels[0].ProvisioningState);
        Assert.Equal("Provisioning", result.HealthModels[1].ProvisioningState);

        // Lean by construction: each serialized item carries ONLY the summary keys (no ARM envelope).
        var json = System.Text.Json.JsonSerializer.Serialize(result, MonitorJsonContext.Default.HealthModelListCommandResult);
        var array = System.Text.Json.Nodes.JsonNode.Parse(json)!["healthModels"]!.AsArray();
        Assert.All(array, item =>
        {
            var keys = ((System.Text.Json.Nodes.JsonObject)item!).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
            Assert.Equal(["id", "location", "name", "provisioningState", "resourceGroup"], keys);
        });
    }

    [Fact]
    public async Task ExecuteAsync_ForwardsResourceGroup_WhenProvided()
    {
        Service.ListHealthModels(Arg.Any<string>(), Arg.Is(TestResourceGroup), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ListHealthModels(Arg.Any<string>(), Arg.Is(TestResourceGroup), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(404, "ResourceGroupNotFound", "Resource group not found.")]
    [InlineData(403, "AuthorizationFailed", "The command cannot list health models because the caller lacks authorization. If the subscription belongs to another tenant, specify --tenant. ARM reports: Forbidden")]
    public async Task ExecuteAsync_MapsServiceFailures(int status, string errorCode, string message)
    {
        Service.ListHealthModels(TestSubscription, TestResourceGroup, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<List<HealthModelSummary>>(new RequestFailedException(status, "Forbidden\nHeaders:\nx-ms-request-id: 1", errorCode, null)));

        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup);

        Assert.Equal((HttpStatusCode)status, response.Status);
        Assert.StartsWith(message, response.Message);
        Assert.DoesNotContain("x-ms-request-id", response.Message);
    }
}
