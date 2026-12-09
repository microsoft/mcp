// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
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

    internal static void ValidateResourceAndTime(string resourceId, string startTime, ValidationResult validation)
    {
        if (resourceId.IndexOfAny(['?', '#', '\\']) >= 0
            || !ResourceIdentifier.TryParse(resourceId, out var arm)
            || arm is null || arm.Parent is null
            || !arm.ResourceType.ToString().Equals(MonitorTracesService.MonitorAccountResourceType, StringComparison.OrdinalIgnoreCase)
            || !arm.Parent.ResourceType.ToString().Equals("Microsoft.Resources/resourceGroups", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(arm.SubscriptionId)
            || string.IsNullOrWhiteSpace(arm.ResourceGroupName)
            || string.IsNullOrWhiteSpace(arm.Name))
        {
            const string message = "--resource-id must be a full Azure Monitor Workspace ARM resource ID.";
            validation.AddError(message, message);
        }
        if (!TryParseUtc(startTime, out _))
        {
            const string message = "--start-time must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidateWindow(string startTime, string endTime, ValidationResult validation, bool milliseconds = false)
    {
        if (!TryParseUtc(endTime, out var end))
        {
            const string message = "--end-time must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
        else if (TryParseUtc(startTime, out var start)
            && (start >= end || (milliseconds && start.ToUnixTimeMilliseconds() >= end.ToUnixTimeMilliseconds())))
        {
            var message = milliseconds
                ? "--end-time must be after --start-time at millisecond precision."
                : "--end-time must be after --start-time.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidateOptionalText(string? value, string option, ValidationResult validation)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            var message = $"{option} must be nonempty when supplied.";
            validation.AddError(message, message);
        }
    }

    internal static TracePortalLinkResult Explorer(TracePortalExplorerGetOptions options)
    {
        var selections = new JsonArray { Selection("StartTime", "Between", options.StartTime, options.EndTime) };
        if (options.MinDurationMs is { } duration)
        {
            selections.Add(duration == decimal.Floor(duration)
                ? Selection("DurationNano", "Gt", duration.ToString("0", CultureInfo.InvariantCulture), "", "ms")
                : Selection("DurationNano", "Gt", decimal.Floor(duration * NanosecondsPerMillisecond).ToString(CultureInfo.InvariantCulture), "", "ns"));
        }
        var spans = new JsonArray();
        if (options.Service is { } service)
        {
            spans.Add(Selection("service.name", "Equals", service));
        }
        if (options.Operation is { } operation)
        {
            spans.Add(Selection("name", "Equals", operation));
        }
        if (options.HasError is { } error)
        {
            spans.Add(Selection("status.code", error ? "Equals" : "NotEquals", "Error"));
        }
        var filters = spans.Count == 0
            ? new JsonArray()
            : new JsonArray(new JsonObject { ["indent"] = 0, ["include"] = true, ["direct"] = true, ["value"] = spans });
        var url = ViewUrl("Microsoft_Azure_WorkbooksExtension", "TraceExplorer.ReactView", new()
        {
            ["resourceId"] = options.ResourceId,
            ["state"] = new JsonObject
            {
                ["traceAccountId"] = options.ResourceId,
                ["traces"] = new JsonObject
                {
                    ["traceFilter"] = new JsonObject { ["indent"] = 0, ["value"] = selections },
                    ["spanFilters"] = filters,
                },
            },
        });
        return new("explorer", url,
            "Service/operation/status filters select matching spans, not chosen-root identity or whole-trace success. "
            + "Duration is trace-level with an explicit ms or ns unit; sub-nanosecond precision is floored.");
    }

    internal static TracePortalLinkResult Details(TracePortalDetailsGetOptions options)
    {
        var arm = new ResourceIdentifier(options.ResourceId);
        var model = new JsonObject
        {
            ["operationId"] = options.TraceId,
            ["timestamp"] = ParseUtc(options.StartTime).ToString("O", CultureInfo.InvariantCulture),
        };
        if (options.EventId is { } eventId)
        {
            model["eventId"] = eventId;
        }
        return new("details", ViewUrl("AppInsightsExtension", "DetailsV2Blade", new()
        {
            ["ComponentId"] = new JsonObject
            {
                ["SubscriptionId"] = arm.SubscriptionId,
                ["ResourceGroup"] = arm.ResourceGroupName,
                ["Name"] = arm.Name,
                ["ResourceId"] = options.ResourceId,
                ["ResourceType"] = s_portalWorkspaceType,
                ["IsAzureFirst"] = true,
            },
            ["DataModel"] = model,
        }));
    }

    internal static TracePortalLinkResult Metrics(TracePortalMetricsGetOptions options)
    {
        var arm = new ResourceIdentifier(options.ResourceId);
        var query = new JsonObject
        {
            ["var-sub"] = arm.SubscriptionId,
            ["var-rg"] = arm.ResourceGroupName,
            ["var-ns"] = MonitorTracesService.MonitorAccountResourceType,
            ["var-res"] = arm.Name,
            ["from"] = ParseUtc(options.StartTime).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["to"] = ParseUtc(options.EndTime).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["var-service"] = options.Service ?? AllMetricLabels,
            ["var-operation"] = options.Operation ?? AllMetricLabels,
            ["var-status"] = options.Status ?? AllMetricLabels,
        };
        return new("metrics", ViewUrl("Microsoft_Azure_Monitoring", "AzureGrafana.ReactView", new()
        {
            ["GalleryType"] = s_portalWorkspaceType,
            ["ResourceId"] = options.ResourceId,
            ["ConfigurationId"] = "MonitorTraceMetricsREDServiceHealth",
            // The dashboard Share contract requires a JSON string, unlike the typed Explorer state.
            ["QueryParams"] = query.ToJsonString(),
        }), "Exact metric labels and millisecond bounds; no duration cohort or arbitrary PromQL. Chart rounding may differ from query totals.");
    }

    private static JsonNode Selection(string field, string op, params string[] values) => new JsonObject
    {
        ["field"] = field,
        ["operator"] = op,
        ["values"] = new JsonArray(values.Select(static value => JsonValue.Create(value)).ToArray()),
    };

    private static bool TryParseUtc(string value, out DateTimeOffset timestamp) =>
        DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp) // cspell:ignore FFFFFFFK
        && timestamp.Offset == TimeSpan.Zero
        && (value.EndsWith('Z') || value.EndsWith("+00:00", StringComparison.Ordinal));

    private static DateTimeOffset ParseUtc(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.None);

    private static string ViewUrl(string extension, string view, JsonObject parameters)
    {
        var url = new StringBuilder($"{PortalBaseUrl}#view/{extension}/{view}");
        foreach (var (key, value) in parameters)
        {
            var plain = value is JsonValue scalar && scalar.TryGetValue<string>(out _);
            url.Append('/').Append(key).Append(plain ? "/" : "~/")
                .Append(Uri.EscapeDataString(plain ? value!.GetValue<string>() : value!.ToJsonString()));
        }
        if (url.Length - PortalBaseUrl.Length > MaxPortalFragmentLength)
        {
            throw new CommandValidationException("Portal link exceeds the PortalFx URL length limit.");
        }
        return url.ToString();
    }
}
