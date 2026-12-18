// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Options;
using Azure.Mcp.Tools.Monitor.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Monitor.Commands.Log;

[CommandMetadata(
    Id = "3f513aea-b6fc-4ad0-8f7d-9fbaa1056ac6",
    Name = "query",
    Title = "Query Log Analytics Workspace",
    Description = """
        Query logs across an ENTIRE Log Analytics workspace using Kusto Query Language (KQL). 
        Use this tool when the user wants to query all resources in a workspace or doesn't specify a particular resource name/ID (e.g., "show all errors in workspace", "query workspace logs", "what happened in my workspace").
        This tool queries across all resources and tables in the workspace.

        When to use: User asks for workspace-wide logs, all resources, or doesn't mention a specific resource.
        When NOT to use: User mentions a specific resource name or Resource ID - use monitor_resource_log_query instead.

        query accepts KQL syntax. Queries are limited to 10,000 characters; tautology patterns such as `or 1==1` and management commands such as `.drop` are rejected.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class WorkspaceLogQueryCommand(ILogger<WorkspaceLogQueryCommand> logger, IMonitorService monitorService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<WorkspaceLogQueryOptions, WorkspaceLogQueryCommand.WorkspaceLogQueryCommandResult>(subscriptionResolver)
{
    private readonly ILogger<WorkspaceLogQueryCommand> _logger = logger;
    private readonly IMonitorService _monitorService = monitorService;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, WorkspaceLogQueryOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var results = await _monitorService.QueryWorkspaceLogs(
                options.Subscription!,
                options.Workspace,
                options.Query,
                options.Table,
                options.Hours,
                options.Limit,
                options.Tenant,
                options.ResourceGroup,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(
                new(results),
                MonitorJsonContext.Default.WorkspaceLogQueryCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing log query command.");
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record WorkspaceLogQueryCommandResult(List<JsonNode> Results);
}
