// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.RegularExpressions;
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
        Supply trace-ids or a filters-only query for the current population, and compare-trace-ids or
        compare-query for the comparison. Query discovery must yield complete sets of 1..1000 distinct IDs;
        capped, partial or interrupted discovery fails rather than silently sampling. Each window is at most one day.
        Uses the same generated percentile/grouping shape for both populations. Default grouping span.name,
        percentiles 50/95/99, include-samples true, resolve-trace-links false and include-rollups false.
        Returns every backend joined current/compareTo/diff row and raw coverage metadata.
        Requires resource-group, workspace, start-time and end-time. Subscription may be omitted when an Azure CLI default is available.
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
        ValidateSelection(options.TraceIds, options.Query, "current", validationResult);
        ValidateSelection(options.CompareTraceIds, options.CompareQuery, "comparison", validationResult);
        if (options.AggregateBy is { Length: > 3 }
            || options.AggregateBy?.Any(field => !TraceQueryValidator.IsFieldReference(NormalizeField(field), allowCustomAttributeNames: true)) == true)
        {
            validationResult.AddError("--aggregate-by accepts at most 3 valid field names.", "--aggregate-by accepts at most 3 valid field names.");
        }
        TraceQueryValidator.ValidateSubtreePrefixes(
            options.ExcludeSubtreePrefixes, options.DeprioritizeSubtreePrefixes, (message, _) => validationResult.AddError(message, message));
        TraceAnalyzeCriticalPathCommand.ValidateCriticalPathPercentiles(options.Percentiles, validationResult);
    }

    protected override string? CompleteRequest(TraceCompareCriticalPathOptions options, TraceComparisonRequest request)
    {
        request.Current.TraceId = NormalizeIds(options.TraceIds);
        request.CompareTo.TraceId = NormalizeIds(options.CompareTraceIds);
        request.Current.Options = TraceAnalyzeCriticalPathCommand.CreateCriticalPathOptions(request.Current.Options!.MaxResults,
            options.ResolveTraceLinks, options.IncludeSamples, options.IncludeRollups, options.ExcludeSubtreePrefixes, options.DeprioritizeSubtreePrefixes);
        return TraceAnalyzeCriticalPathCommand.BuildCriticalPathQuery(options.AggregateBy?.Select(NormalizeField).ToArray(), options.Percentiles);
    }

    // Some GUID formats contain commas, so normalize before the backend's comma-separated list.
    private static string? NormalizeIds(string[]? ids) =>
        ids is null ? null : string.Join(",", ids.Select(id => Guid.Parse(id.Trim()).ToString("N")).Distinct());

    private static void ValidateSelection(string[]? ids, string? query, string population, ValidationResult validation)
    {
        string? error = null;
        if ((ids is null) == (query is null))
        {
            error = $"Supply trace IDs or a filter query for the {population} population, not both.";
        }
        else if (ids is not null && (ids.Length is < 1 or > 1000 || ids.Any(id =>
            !Guid.TryParse(id.Trim(), out _) && (id.Trim().Length != 32 || !id.Trim().All(Uri.IsHexDigit)))))
        {
            error = $"The {population} population requires 1..1000 trace IDs (32 hexadecimal characters or GUIDs).";
        }
        else if (query is not null)
        {
            try
            {
                string structure = LogSearchQueryValidator.BlankQuotedTextAndRejectComments(query);
                string[] sections = structure.Split("$$", 2, StringSplitOptions.None);
                string? spanBlock = sections.Length == 2 ? sections[1].Trim() : null;
                if (!Regex.IsMatch(sections[0], @"^\s*(?:Traces|T)\s*(?:\||$)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                    || Regex.Matches(structure, @"\|\s*(\w+)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)).Any(match => match.Groups[1].Value != "where")
                    || (spanBlock is not null && (!spanBlock.StartsWith("<<", StringComparison.Ordinal)
                        || spanBlock.IndexOf("<<", 2, StringComparison.Ordinal) >= 0
                        || spanBlock.IndexOf(">>", StringComparison.Ordinal) != spanBlock.Length - 2)))
                {
                    error = $"The {population} selection query must start with Traces or T and contain only where filters and optionally one $$ span-membership block.";
                }
            }
            catch (CommandValidationException ex)
            {
                error = $"Invalid {population} selection query: {ex.Message}";
            }
        }
        if (error is not null)
        {
            validation.AddError(error, error);
        }
    }

    private static string NormalizeField(string field)
    {
        string value = field.Trim();
        return value.StartsWith("['", StringComparison.Ordinal) && value.EndsWith("']", StringComparison.Ordinal) ? value[2..^2] : value;
    }
}

