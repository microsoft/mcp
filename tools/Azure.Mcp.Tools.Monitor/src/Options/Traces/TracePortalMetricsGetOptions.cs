// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.Traces;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.Traces;

public sealed class TracePortalMetricsGetOptions
{
    [Option(Description = "Full Azure Monitor Workspace ARM resource ID, not a trace account GUID.")]
    public required string ResourceId { get; set; }

    [Option(Description = "Investigation start as an explicit UTC ISO 8601 timestamp.")]
    public required string StartTime { get; set; }

    [Option(Description = "Investigation end as an explicit UTC ISO 8601 timestamp after start-time at millisecond precision.")]
    public required string EndTime { get; set; }

    [Option(Description = "Exact observed trace.service.name metric label; omit for all services.")]
    public string? Service { get; set; }

    [Option(Description = "Exact observed trace.name metric label; omit for all operations.")]
    public string? Operation { get; set; }

    [Option(Description = "Exact trace.status metric label: ok or error; omit for all statuses.")]
    public TraceMetricStatus? Status { get; set; }
}
