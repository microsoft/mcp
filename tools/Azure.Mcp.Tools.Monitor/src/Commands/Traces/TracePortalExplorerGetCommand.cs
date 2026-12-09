// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Monitor.Commands.Traces;

[CommandMetadata(
    Id = "380458df-d544-46b4-9a65-1681b25860fe",
    Name = "get",
    Title = "Get Trace Explorer Portal Link",
    Description = """
        Build a filtered Azure Portal Trace Explorer link for an Azure Monitor Workspace and UTC window.
        Service/operation/error filters match the same span, not chosen-root identity or whole-trace
        health. Returns view, url and scopeNotice; builds offline without querying or verifying access.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalExplorerGetCommand(ILogger<TracePortalExplorerGetCommand> logger)
    : BaseCommand<TracePortalExplorerGetOptions, TracePortalLinkResult>
{
    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void ValidateOptions(TracePortalExplorerGetOptions options, ValidationResult validationResult)
    {
        TraceValidator.ValidatePortalResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TraceValidator.ValidatePortalWindow(options.StartTime, options.EndTime, validationResult);
        TraceValidator.ValidateOptionalText(options.Service, "--service", validationResult);
        TraceValidator.ValidateOptionalText(options.Operation, "--operation", validationResult);
        if (options.MinDurationMs is < 0 or > TracePortalLinkBuilder.MaxDurationMilliseconds)
        {
            var message = $"--min-duration-ms must be nonnegative and fit an integer nanosecond duration (at most {TracePortalLinkBuilder.MaxDurationMilliseconds} ms).";
            validationResult.AddError(message, message);
        }
    }

    public override Task<CommandResponse> ExecuteAsync(CommandContext context, TracePortalExplorerGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            SetResult(context, TracePortalLinkBuilder.Explorer(options));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error building trace Explorer portal link.");
            HandleException(context, ex);
        }
        return Task.FromResult(context.Response);
    }
}
