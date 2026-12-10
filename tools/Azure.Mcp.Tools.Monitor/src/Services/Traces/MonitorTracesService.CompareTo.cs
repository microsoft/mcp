// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Models.Traces;

namespace Azure.Mcp.Tools.Monitor.Services.Traces;

public sealed partial class MonitorTracesService
{
    private const string CompareStatisticsEndpointPath = "traces:compare-statistics";
    private const string CompareAttributesEndpointPath = "traces:compare-attributes";
    private const string CompareCriticalPathEndpointPath = "traces:compare-critical-path";

    public async Task<TraceQueryResult> ComparePopulationsAsync(
        string subscription,
        string resourceGroup,
        string workspace,
        string analysis,
        TraceComparisonRequest request,
        string? criticalPathQuery = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        string endpointPath = analysis switch
        {
            TraceComparisonAnalysis.Statistics => CompareStatisticsEndpointPath,
            TraceComparisonAnalysis.Attributes => CompareAttributesEndpointPath,
            TraceComparisonAnalysis.CriticalPath => CompareCriticalPathEndpointPath,
            _ => throw new ArgumentException("Unknown trace comparison operation.", nameof(analysis)),
        };

        ValidateRequiredParameters(
            (nameof(subscription), subscription), (nameof(resourceGroup), resourceGroup), (nameof(workspace), workspace));
        var session = await OpenSessionAsync(subscription, resourceGroup, workspace, tenant, cancellationToken);
        // CompareTo's body accepts the workspace account ID, not the longer ARM resource ID.
        request.TraceAccountId = session.AccountId is { Length: > 0 and <= 100 } accountId
            && !string.IsNullOrWhiteSpace(accountId) ? accountId
            : throw new InvalidOperationException("The workspace does not publish a valid accountId required for trace comparisons.");
        if (analysis == TraceComparisonAnalysis.CriticalPath)
        {
            int maxResults = request.Current.Options?.MaxResults ?? 10000;
            ValidateComparisonIdLimit(request.Current.TraceId!.Split(',').Length, maxResults);
            ValidateComparisonIdLimit(request.CompareTo.TraceId!.Split(',').Length, maxResults);
            request.Current.Query = criticalPathQuery;
        }

        using var content = RequestContent.Create(
            JsonSerializer.SerializeToUtf8Bytes(request, MonitorJsonContext.Default.TraceComparisonRequest));
        string operationId = await SendSubmitAsync(session, endpointPath, content, cancellationToken);

        // The per-population limit does not cap the joined output.
        return await PollForResultsAsync(session, operationId, 1000, int.MaxValue, false, cancellationToken);
    }

    private static void ValidateComparisonIdLimit(int count, int maxResults)
    {
        if (count > maxResults)
        {
            throw new InvalidOperationException(
                "A critical-path population exceeds --max-results; narrow the selection or increase the limit. No sampled comparison was submitted.");
        }
    }
}
