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
    Id = "674c3d66-64de-49e5-bdea-05453da56273",
    Name = "get",
    Title = "Get Trace Details Portal Link",
    Description = """
        Build an Azure Portal transaction Details link from a workspace ARM ID, observed trace_id and
        actual UTC trace start. Optional event-id is a telemetry record ID, not span_id. Returns view
        and url; builds without querying or verifying access.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalDetailsGetCommand(ILogger<TracePortalDetailsGetCommand> logger)
    : BaseCommand<TracePortalDetailsGetOptions, TracePortalLinkResult>
{
    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void ValidateOptions(TracePortalDetailsGetOptions options, ValidationResult validationResult)
    {
        TraceValidator.ValidatePortalResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TraceValidator.ValidateOptionalText(options.EventId, validationResult);
        if (!TraceValidator.IsValidTraceId(options.TraceId))
        {
            var message = $"{TraceValidator.Flag(nameof(options.TraceId))} must be 32 hex characters or a valid GUID.";
            validationResult.AddError(message, message);
        }
    }

    public override Task<CommandResponse> ExecuteAsync(CommandContext context, TracePortalDetailsGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            SetResult(context, TracePortalLinkBuilder.Details(options));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error building trace Details portal link.");
            HandleException(context, ex);
        }
        return Task.FromResult(context.Response);
    }
}
