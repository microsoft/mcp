// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Azure.Mcp.Tools.Monitor.Validation;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Monitor.Commands.Traces;

internal static class TracePortalLinkBuilder
{
    private const long NanosecondsPerMillisecond = TimeSpan.TicksPerMillisecond * TimeSpan.NanosecondsPerTick;
    private const string PortalBaseUrl = "https://portal.azure.com/";
    private const int MaxPortalFragmentLength = 1_000_000;
    private static readonly string s_portalWorkspaceType = MonitorTracesService.MonitorAccountResourceType.ToLowerInvariant();

    internal const long MaxDurationMilliseconds = long.MaxValue / NanosecondsPerMillisecond;
    internal const string AllMetricLabels = "$__all";

    internal static TracePortalLinkResult Explorer(TracePortalExplorerGetOptions options)
    {
        var selections = new List<TraceExplorerSelection> { new("StartTime", "Between", [options.StartTime, options.EndTime]) };
        if (options.MinDurationMs is { } duration)
        {
            selections.Add(duration == decimal.Floor(duration)
                ? new("DurationNano", "Gt", [duration.ToString("0", CultureInfo.InvariantCulture), "", "ms"])
                : new("DurationNano", "Gt", [decimal.Floor(duration * NanosecondsPerMillisecond).ToString(CultureInfo.InvariantCulture), "", "ns"]));
        }
        var spans = new List<TraceExplorerSelection>();
        if (options.Service is { } service)
        {
            spans.Add(new("service.name", "Equals", [service]));
        }
        if (options.Operation is { } operation)
        {
            spans.Add(new("name", "Equals", [operation]));
        }
        if (options.HasError is { } error)
        {
            spans.Add(new("status.code", error ? "Equals" : "NotEquals", ["Error"]));
        }
        var state = new TraceExplorerState(options.ResourceId,
            new(new(0, selections), spans.Count == 0 ? [] : [new(0, Include: true, Direct: true, spans)]));
        var url = ViewUrl("Microsoft_Azure_WorkbooksExtension/TraceExplorer.ReactView",
            ("resourceId", options.ResourceId),
            ("state~", JsonSerializer.Serialize(state, MonitorJsonContext.Default.TraceExplorerState)));
        return new("explorer", url,
            "Service/operation/status filters select matching spans, not chosen-root identity or whole-trace success. "
            + "Duration is trace-level with an explicit ms or ns unit; sub-nanosecond precision is floored.");
    }

    internal static TracePortalLinkResult Details(TracePortalDetailsGetOptions options)
    {
        var arm = new ResourceIdentifier(options.ResourceId);
        var component = new TraceDetailsComponent(
            arm.SubscriptionId!, arm.ResourceGroupName!, arm.Name, options.ResourceId, s_portalWorkspaceType, IsAzureFirst: true);
        var data = new TraceDetailsData(
            options.TraceId, TraceValidator.ParsePortalUtc(options.StartTime).ToString("O", CultureInfo.InvariantCulture), options.EventId);
        return new("details", ViewUrl("AppInsightsExtension/DetailsV2Blade",
            ("ComponentId~", JsonSerializer.Serialize(component, MonitorJsonContext.Default.TraceDetailsComponent)),
            ("DataModel~", JsonSerializer.Serialize(data, MonitorJsonContext.Default.TraceDetailsData))));
    }

    internal static TracePortalLinkResult Metrics(TracePortalMetricsGetOptions options)
    {
        var arm = new ResourceIdentifier(options.ResourceId);
        const string timestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
        var query = new TraceMetricsQuery(
            arm.SubscriptionId!, arm.ResourceGroupName!, MonitorTracesService.MonitorAccountResourceType, arm.Name,
            TraceValidator.ParsePortalUtc(options.StartTime).ToString(timestampFormat, CultureInfo.InvariantCulture),
            TraceValidator.ParsePortalUtc(options.EndTime).ToString(timestampFormat, CultureInfo.InvariantCulture),
            options.Service ?? AllMetricLabels, options.Operation ?? AllMetricLabels, options.Status ?? AllMetricLabels);
        return new("metrics", ViewUrl("Microsoft_Azure_Monitoring/AzureGrafana.ReactView",
            ("GalleryType", s_portalWorkspaceType),
            ("ResourceId", options.ResourceId),
            ("ConfigurationId", "MonitorTraceMetricsREDServiceHealth"),
            // Grafana expects string JSON, not a typed Portal parameter.
            ("QueryParams", JsonSerializer.Serialize(query, MonitorJsonContext.Default.TraceMetricsQuery))),
            "Exact metric labels and millisecond bounds; no duration cohort or arbitrary PromQL. Chart rounding may differ from query totals.");
    }

    private static string ViewUrl(string view, params (string Name, string Value)[] parameters)
    {
        var url = new StringBuilder($"{PortalBaseUrl}#view/{view}");
        foreach (var (key, value) in parameters)
        {
            url.Append('/').Append(key).Append('/').Append(Uri.EscapeDataString(value));
        }
        if (url.Length - PortalBaseUrl.Length > MaxPortalFragmentLength)
        {
            throw new CommandValidationException("Portal link exceeds the PortalFx URL length limit.");
        }
        return url.ToString();
    }
}
