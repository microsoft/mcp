// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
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
        Build an Azure Portal Trace Explorer link for a workspace and UTC window, without querying Azure.
        Optional filters match caller-supplied fields on the same span, not necessarily the root.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalExplorerGetCommand(ILogger<TracePortalExplorerGetCommand> logger)
    : BaseCommand<TracePortalExplorerGetOptions, TracePortalLinkResult>
{
    private static readonly JsonTypeInfo<List<TraceExplorerSelection>> s_spanFiltersType =
        new MonitorJsonContext(new JsonSerializerOptions(MonitorJsonContext.Default.Options)
        {
            AllowDuplicateProperties = false
        }).ListTraceExplorerSelection;

    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void PostBindOptions(TracePortalExplorerGetOptions options)
    {
        if (options.SpanFilters is { } json)
        {
            const string message = "--span-filters must encode a JSON array of objects with field, operator, and values, without extra or duplicate properties.";
            try
            {
                options.SpanSelections = JsonSerializer.Deserialize(json, s_spanFiltersType)
                    ?? throw new CommandValidationException(message);
            }
            catch (JsonException)
            {
                throw new CommandValidationException(message);
            }
        }
    }

    public override void ValidateOptions(TracePortalExplorerGetOptions options, ValidationResult validationResult)
    {
        TraceValidator.ValidatePortalResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TraceValidator.ValidatePortalWindow(options.StartTime, options.EndTime, validationResult);
        if (options.SpanSelections.Any(static filter => filter is null || string.IsNullOrWhiteSpace(filter.Field)
            || filter.Operator is not ("Equals" or "NotEquals") || filter.Values is not [not null]))
        {
            const string message = "--span-filters entries require a field name, Equals or NotEquals, and one string value.";
            validationResult.AddError(message, message);
        }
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
