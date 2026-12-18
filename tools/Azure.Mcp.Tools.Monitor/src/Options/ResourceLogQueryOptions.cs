// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options;

public sealed class ResourceLogQueryOptions : ISubscriptionOption
{
    [Option(Description = MonitorOptionDescriptions.Query)]
    public required string Query { get; set; }

    [Option(Description = MonitorOptionDescriptions.Hours, DefaultValue = 24)]
    public int? Hours { get; set; }

    [Option(Description = MonitorOptionDescriptions.Limit, DefaultValue = 20)]
    public int? Limit { get; set; }

    [Option(Description = MonitorOptionDescriptions.Table)]
    public string? Table { get; set; }

    [Option(Description = "The full Azure Resource ID to query logs for. Example: /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.OperationalInsights/workspaces/<ws>. For Application Insights telemetry (requests, dependencies, exceptions, traces) of a Function App or web app, use the Application Insights resource ID (/subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.Insights/components/<name>), not the app's resource ID.")]
    public required string ResourceId { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

}
