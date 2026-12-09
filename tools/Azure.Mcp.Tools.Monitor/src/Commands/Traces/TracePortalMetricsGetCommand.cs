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
    Id = "120a2db4-c114-4e29-926d-0f5dd0f6f795",
    Name = "get",
    Title = "Get Trace Metrics Portal Link",
    Description = """
        Build an Azure Portal trace-metrics RED Service Health dashboard link for a workspace ARM ID and
        UTC window. Service/operation/status are exact metric labels, not arbitrary PromQL or duration
        cohorts. Returns view, url and scopeNotice; builds without querying or verifying access.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalMetricsGetCommand(ILogger<TracePortalMetricsGetCommand> logger)
    : BaseCommand<TracePortalMetricsGetOptions, TracePortalLinkResult>
{
    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void ValidateOptions(TracePortalMetricsGetOptions options, ValidationResult validationResult)
    {
        TraceValidator.ValidatePortalResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TraceValidator.ValidatePortalWindow(options.StartTime, options.EndTime, validationResult, milliseconds: true);
        TraceValidator.ValidateOptionalText(options.Service, validationResult);
        TraceValidator.ValidateOptionalText(options.Operation, validationResult);
        if (options.Service == TracePortalLinkBuilder.AllMetricLabels || options.Operation == TracePortalLinkBuilder.AllMetricLabels)
        {
            var message = $"{TraceValidator.Flag(nameof(options.Service))} and {TraceValidator.Flag(nameof(options.Operation))} cannot use the Grafana all-labels value; omit the option to select all.";
            validationResult.AddError(message, message);
        }
        if (options.Status is not (null or "ok" or "error"))
        {
            var message = $"{TraceValidator.Flag(nameof(options.Status))} must be ok or error when supplied.";
            validationResult.AddError(message, message);
        }
    }

    public override Task<CommandResponse> ExecuteAsync(CommandContext context, TracePortalMetricsGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            SetResult(context, TracePortalLinkBuilder.Metrics(options));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error building trace metrics portal link.");
            HandleException(context, ex);
        }
        return Task.FromResult(context.Response);
    }
}
