// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.Traces;

public sealed class TracePortalDetailsGetOptions
{
    [Option(Description = "Full Azure Monitor Workspace ARM resource ID, not a trace account GUID.")]
    public required string ResourceId { get; set; }

    [Option(Description = "Nonzero 32-hex trace_id from a query result.")]
    public required string TraceId { get; set; }

    [Option(Description = "Actual trace start converted from start_time_unix_nano to an explicit UTC ISO 8601 timestamp, not wall-clock now.")]
    public required string StartTime { get; set; }

    [Option(Description = "Optional unique telemetry event ID from Portal critical-path results, not span_id.")]
    public string? EventId { get; set; }
}
