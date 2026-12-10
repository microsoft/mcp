// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Azure.Mcp.Tools.Monitor.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Monitor.Commands.Traces;

[CommandMetadata(Id = "43a0643d-44ae-4379-a0f0-c2ff841bdbb8", Name = "compare-critical-path", Title = "Compare Trace Critical Paths",
    Description = """
        Compare critical-path latency between two trace populations, with independent optional time windows.
        Supply 1..1000 trace-ids for the current population and 1..1000 compare-trace-ids for the comparison.
        Each window is at most one day.
        Uses the same generated percentile/grouping shape for both populations. Default grouping span.name,
        percentiles 50/95/99, include-samples true, resolve-trace-links false and include-rollups false.
        Returns every backend joined current/compareTo/diff row and raw coverage metadata.
        Requires resource-group, workspace, trace-ids, compare-trace-ids, start-time and end-time. Subscription may be omitted when an Azure CLI default is available.
        Continue a running comparison with monitor traces query resume using operationId; never resubmit.
        Azure public cloud only; the caller needs workspace read access. Feature-disabled API errors surface directly.
        """,
    OperationPlane = ToolOperationPlane.Data, Destructive = false, Idempotent = true, OpenWorld = false,
    ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class TraceCompareCriticalPathCommand(
    ILogger<TraceCompareCriticalPathCommand> logger,
    IMonitorTracesService service,
    ISubscriptionResolver subscriptionResolver)
    : BaseTraceCompareCommand<TraceCompareCriticalPathOptions>(logger, service, subscriptionResolver, TraceComparisonAnalysis.CriticalPath)
{
    protected override void ValidatePopulations(TraceCompareCriticalPathOptions options, ValidationResult validationResult)
    {
        int limit = Math.Clamp(options.MaxResults ?? 10000, 1, 10000);
        ValidateSelection(options.TraceIds, "current", limit, validationResult);
        ValidateSelection(options.CompareTraceIds, "comparison", limit, validationResult);
        if (options.AggregateBy is { Length: > 3 }
            || options.AggregateBy?.Any(field => !TraceQueryValidator.IsFieldReference(NormalizeField(field), allowCustomAttributeNames: true)) == true)
        {
            validationResult.AddError("--aggregate-by accepts at most 3 valid field names.", "--aggregate-by accepts at most 3 valid field names.");
        }
        if (options.ExcludeSubtreePrefixes?.Any(string.IsNullOrWhiteSpace) == true)
        {
            validationResult.AddError("Exclude subtree prefixes must not be empty or whitespace.", "Invalid exclude subtree prefixes.");
        }
        if (options.DeprioritizeSubtreePrefixes?.Any(string.IsNullOrWhiteSpace) == true)
        {
            validationResult.AddError("Deprioritize subtree prefixes must not be empty or whitespace.", "Invalid deprioritize subtree prefixes.");
        }
        if (options.ExcludeSubtreePrefixes is { } excludePrefixes && options.DeprioritizeSubtreePrefixes is { } deprioritizePrefixes
            && !excludePrefixes.Any(string.IsNullOrWhiteSpace) && !deprioritizePrefixes.Any(string.IsNullOrWhiteSpace)
            && excludePrefixes.Intersect(deprioritizePrefixes, StringComparer.Ordinal).Any())
        {
            validationResult.AddError("The exact same subtree prefix cannot appear in both prefix lists.", "Conflicting subtree prefixes.");
        }
        TraceAnalyzeCriticalPathCommand.ValidateCriticalPathPercentiles(options.Percentiles, validationResult);
    }

    protected override void CompleteRequest(TraceCompareCriticalPathOptions options, TraceComparisonRequest request)
    {
        request.Current.TraceId = NormalizeIds(options.TraceIds);
        request.CompareTo.TraceId = NormalizeIds(options.CompareTraceIds);
        request.Current.Options = new()
        {
            MaxResults = request.Current.Options!.MaxResults,
            ResolveTraceLinks = options.ResolveTraceLinks ?? false,
            IncludeSamples = options.IncludeSamples ?? true,
            IncludeRollups = options.IncludeRollups ?? false,
            ExcludeSubtreePrefixes = options.ExcludeSubtreePrefixes,
            DeprioritizeSubtreePrefixes = options.DeprioritizeSubtreePrefixes,
        };
        request.Current.Query = TraceAnalyzeCriticalPathCommand.BuildCriticalPathQuery(options.AggregateBy?.Select(NormalizeField).ToArray(), options.Percentiles);
    }

    // Some GUID formats contain commas, so normalize before the backend's comma-separated list.
    private static string NormalizeIds(string[] ids) =>
        string.Join(",", ids.Select(id => Guid.Parse(id.Trim()).ToString("N")).Distinct());

    private static void ValidateSelection(string[]? ids, string population, int limit, ValidationResult validation)
    {
        if (ids is not { Length: >= 1 and <= 1000 } || ids.Any(id =>
            !Guid.TryParse(id.Trim(), out _) && (id.Trim().Length != 32 || !id.Trim().All(Uri.IsHexDigit))))
        {
            string error = $"The {population} population requires 1..1000 trace IDs (32 hexadecimal characters or GUIDs).";
            validation.AddError(error, error);
        }
        else if (ids.Select(id => Guid.Parse(id.Trim())).Distinct().Count() > limit)
        {
            string error = $"The {population} population exceeds --max-results; narrow the selection or increase the limit.";
            validation.AddError(error, error);
        }
    }

    private static string NormalizeField(string field)
    {
        string value = field.Trim();
        return value.StartsWith("['", StringComparison.Ordinal) && value.EndsWith("']", StringComparison.Ordinal) ? value[2..^2] : value;
    }
}

