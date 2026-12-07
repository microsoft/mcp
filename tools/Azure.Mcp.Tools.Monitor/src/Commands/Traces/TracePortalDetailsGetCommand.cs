// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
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
        and url; builds offline without querying or verifying access.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalDetailsGetCommand(ILogger<TracePortalDetailsGetCommand> logger)
    : BaseCommand<TracePortalDetailsGetOptions, TracePortalLinkResult>
{
    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void ValidateOptions(TracePortalDetailsGetOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        TracePortalLinkBuilder.ValidateResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TracePortalLinkBuilder.ValidateOptionalText(options.EventId, "--event-id", validationResult);
        if (options.TraceId.Length != 32 || !options.TraceId.All(Uri.IsHexDigit) || options.TraceId.All(static c => c == '0'))
        {
            const string message = "--trace-id must be a nonzero 32-hex trace ID from a query result.";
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
