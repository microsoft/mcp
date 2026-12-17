// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Services;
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
}
