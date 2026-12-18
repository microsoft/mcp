// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests;

public class MonitorServiceLogQueryTests
{
    private readonly IMonitorService _service = new MonitorService(
        Substitute.For<IAzureService>(),
        Substitute.For<IResourceResolverService>(),
        NullLogger<MonitorService>.Instance);

    [Fact]
    public async Task QueryWorkspaceLogs_PredefinedQueryWithoutTable_ThrowsActionableValidationError()
    {
        var ex = await Assert.ThrowsAsync<CommandValidationException>(() => _service.QueryWorkspaceLogs(
            "sub", "workspace", "recent", null, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("--table is required", ex.Message);
        Assert.Contains("predefined", ex.Message);
    }

    [Fact]
    public async Task QueryResourceLogs_PredefinedQueryWithoutTable_ThrowsActionableValidationError()
    {
        var ex = await Assert.ThrowsAsync<CommandValidationException>(() => _service.QueryResourceLogs(
            "sub", "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Web/sites/app", "errors", null,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("--table is required", ex.Message);
    }

    [Fact]
    public void SelectWorkspace_DuplicateNameWithoutResourceGroup_ThrowsActionableValidationError()
    {
        WorkspaceInfo[] workspaces =
        [
            new() { Name = "shared-workspace", CustomerId = "11111111-1111-1111-1111-111111111111" },
            new() { Name = "SHARED-WORKSPACE", CustomerId = "22222222-2222-2222-2222-222222222222" }
        ];

        var ex = Assert.Throws<CommandValidationException>(() =>
            MonitorService.SelectWorkspace(workspaces, "shared-workspace", resourceGroup: null, rejectAmbiguousName: true));

        Assert.Contains("shared-workspace", ex.Message);
        Assert.Contains("--resource-group", ex.Message);
        Assert.Contains("workspace ID (GUID)", ex.Message);
        Assert.DoesNotContain("shared-workspace", ex.TelemetrySafeMessage);
    }

    [Theory]
    [InlineData("unique-workspace", "33333333-3333-3333-3333-333333333333")]
    [InlineData("22222222-2222-2222-2222-222222222222", "22222222-2222-2222-2222-222222222222")]
    public void SelectWorkspace_UniqueNameOrId_ResolvesWorkspace(string workspace, string expectedId)
    {
        WorkspaceInfo[] workspaces =
        [
            new() { Name = "shared-workspace", CustomerId = "11111111-1111-1111-1111-111111111111" },
            new() { Name = "shared-workspace", CustomerId = "22222222-2222-2222-2222-222222222222" },
            new() { Name = "unique-workspace", CustomerId = "33333333-3333-3333-3333-333333333333" }
        ];

        var result = MonitorService.SelectWorkspace(workspaces, workspace, resourceGroup: null, rejectAmbiguousName: true);

        Assert.Equal(expectedId, result.CustomerId);
    }

    [Theory]
    [InlineData("'where' operator: Failed to resolve table or column expression named 'traces'", "traces")]
    [InlineData("SEM0100: Failed to resolve table or column expression named 'customEvents'", "customEvents")]
    public void TryGetUnresolvedClassicAppInsightsTable_DetectsClassicTable(string message, string expected)
    {
        Assert.True(MonitorService.TryGetUnresolvedClassicAppInsightsTable(message, out var table));
        Assert.Equal(expected, table);
    }

    [Theory]
    [InlineData("'where' operator: Failed to resolve table or column expression named 'MyCustomTable_CL'")]
    [InlineData("Some other failure")]
    [InlineData(null)]
    public void TryGetUnresolvedClassicAppInsightsTable_IgnoresOtherErrors(string? message)
    {
        Assert.False(MonitorService.TryGetUnresolvedClassicAppInsightsTable(message, out _));
    }

    [Fact]
    public void BuildClassicAppInsightsTableMessage_NamesWorkspaceTableAndLinkedComponents()
    {
        const string componentId = "/subscriptions/sub/resourceGroups/rg/providers/microsoft.insights/components/app1";
        var message = MonitorService.BuildClassicAppInsightsTableMessage(
            "exceptions", "ws", [componentId, componentId.Replace("app1", "app2")]);

        Assert.Contains("'AppExceptions'", message);
        Assert.Contains("TimeGenerated instead of timestamp", message);
        Assert.Contains("monitor_resource_log_query", message);
        Assert.Contains(componentId, message);
    }

    [Fact]
    public async Task LinkedComponentDiscovery_Forbidden_PreservesWorkspaceTableGuidance()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var azureService = Substitute.For<IAzureService>();
        azureService.GetSubscription("sub", null, cancellationToken)
            .Returns(Task.FromException<SubscriptionResource>(new RequestFailedException(403, "Forbidden")));
        var service = new MonitorService(azureService, Substitute.For<IResourceResolverService>(), NullLogger<MonitorService>.Instance);

        var components = await service.TryListLinkedApplicationInsightsComponents("/workspace", "sub", null, cancellationToken);
        var message = MonitorService.BuildClassicAppInsightsTableMessage("traces", "ws", components);

        Assert.Contains("'AppTraces'", message);
        Assert.Contains("Could not look up", message);
        Assert.DoesNotContain("No Application Insights resource", message);
    }

    [Fact]
    public async Task LinkedComponentDiscovery_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var azureService = Substitute.For<IAzureService>();
        azureService.GetSubscription("sub", null, cts.Token)
            .Returns(Task.FromCanceled<SubscriptionResource>(cts.Token));
        var service = new MonitorService(azureService, Substitute.For<IResourceResolverService>(), NullLogger<MonitorService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.TryListLinkedApplicationInsightsComponents("/workspace", "sub", null, cts.Token));
    }

    [Fact]
    public void BuildClassicAppInsightsTableMessage_NoLinkedComponents_ReportsNoneFound()
    {
        var message = MonitorService.BuildClassicAppInsightsTableMessage("traces", "ws", []);

        Assert.Contains("'AppTraces'", message);
        Assert.Contains("No Application Insights resource", message);
    }

    [Theory]
    [InlineData("my-function-app")]
    [InlineData("not a resource id")]
    public async Task QueryResourceLogs_ResourceNameInsteadOfId_ThrowsActionableValidationError(string resourceId)
    {
        var ex = await Assert.ThrowsAsync<CommandValidationException>(() => _service.QueryResourceLogs(
            "sub", resourceId, "requests | take 5", null, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("full Azure resource ID", ex.Message);
        Assert.Contains("Microsoft.Insights/components", ex.Message);
    }

    [Fact]
    public void BuildResourceClassicAppInsightsTableMessage_PointsToApplicationInsightsResources()
    {
        var siteId = new ResourceIdentifier("/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Web/sites/app");
        const string componentId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/microsoft.insights/components/insights";

        var message = MonitorService.BuildResourceClassicAppInsightsTableMessage("requests", siteId, [componentId]);

        Assert.Contains("'requests'", message);
        Assert.Contains("'app'", message);
        Assert.Contains("--resource-id", message);
        Assert.Contains(componentId, message);
    }

    [Fact]
    public void BuildResourceClassicAppInsightsTableMessage_NoComponents_ReportsNoneFound()
    {
        var siteId = new ResourceIdentifier("/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Web/sites/app");

        var message = MonitorService.BuildResourceClassicAppInsightsTableMessage("traces", siteId, []);

        Assert.Contains("No Application Insights resource was found in resource group 'rg'", message);
    }
}
