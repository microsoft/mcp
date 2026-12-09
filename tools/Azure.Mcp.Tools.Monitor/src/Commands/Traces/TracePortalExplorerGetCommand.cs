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
        Optional trace filters and span groups; each span group matches one span, not necessarily the root.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false, Idempotent = true, OpenWorld = false, ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TracePortalExplorerGetCommand(ILogger<TracePortalExplorerGetCommand> logger)
    : BaseCommand<TracePortalExplorerGetOptions, TracePortalLinkResult>
{
    private static readonly JsonTypeInfo<TraceExplorerFilters> s_filtersType =
        new MonitorJsonContext(new JsonSerializerOptions(MonitorJsonContext.Default.Options)
        {
            AllowDuplicateProperties = false
        }).TraceExplorerFilters;

    public override JsonTypeInfo<TracePortalLinkResult> ResultTypeInfo => MonitorJsonContext.Default.TracePortalLinkResult;

    public override void PostBindOptions(TracePortalExplorerGetOptions options)
    {
        if (options.Filters is not { } json)
        {
            return;
        }
        TraceExplorerFilters? filters;
        try
        {
            filters = JsonSerializer.Deserialize(json, s_filtersType);
        }
        catch (JsonException)
        {
            filters = null;
        }
        if (filters is null)
        {
            throw new CommandValidationException($"{TraceValidator.Flag(nameof(options.Filters))} must encode a JSON object with optional trace and spanGroups arrays, without extra or duplicate properties.");
        }
        options.TraceSelections = [.. (filters.Trace ?? []).Select(filter => Selection(filter, span: false))];
        options.SpanFilterGroups = [.. (filters.SpanGroups ?? [])
            .Select(group => group?.Filters ?? throw new CommandValidationException("Each span filter group must contain a filters array."))
            .Where(static group => group.Length > 0)
            .Select(group => new TraceExplorerSpanFilter(
                Guid.NewGuid().ToString(), [.. group.Select(filter => Selection(filter, span: true))], 0, Include: true, Direct: true))];
    }

    // Mirrors Limn PortalUrlTools filter building.
    private static TraceExplorerSelection Selection(TraceFilter? filter, bool span)
    {
        if (filter is null || string.IsNullOrWhiteSpace(filter.Field) || filter.Values is not { Length: > 0 })
        {
            throw new CommandValidationException("Each filter requires a field and at least one value.");
        }
        if (filter.Operator is { } requested && !Enum.IsDefined(requested))
        {
            throw new CommandValidationException($"Unknown operator '{requested}' for field '{filter.Field}'.");
        }
        var op = filter.Operator ?? (filter.Values.Length > 1 ? TraceFilterOperator.In : TraceFilterOperator.Equals);
        if (op is TraceFilterOperator.Between or TraceFilterOperator.NotBetween
            && (filter.Values.Length < 2 || filter.Values.Take(2).Any(string.IsNullOrWhiteSpace)))
        {
            throw new CommandValidationException($"Filter '{filter.Field}' requires two values for {op}.");
        }
        // Trace Explorer's span field is duration_nano; query syntax calls it span.duration_nano (Limn PortalUrlTools.cs:227).
        var name = span && filter.Field == "span.duration_nano" ? "duration_nano" : filter.Field;
        return new(name, name, op.ToString(), filter.Values);
    }

    public override void ValidateOptions(TracePortalExplorerGetOptions options, ValidationResult validationResult)
    {
        TraceValidator.ValidatePortalResourceAndTime(options.ResourceId, options.StartTime, validationResult);
        TraceValidator.ValidatePortalWindow(options.StartTime, options.EndTime, validationResult);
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
