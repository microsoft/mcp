// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.Traces;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.Traces;

public sealed class TracePortalExplorerGetOptions
{
    [Option(Description = "Full Azure Monitor Workspace ARM resource ID, not a trace account GUID.")]
    public required string ResourceId { get; set; }

    [Option(Description = "Investigation start as an explicit UTC ISO 8601 timestamp.")]
    public required string StartTime { get; set; }

    [Option(Description = "Investigation end as an explicit UTC ISO 8601 timestamp after start-time.")]
    public required string EndTime { get; set; }

    [Option(Description = """JSON-encoded string: {"trace":[filter],"spanGroups":[{"filters":[filter]}]}. Trace filters combine with the time window; each span group matches one span. A filter is {"field","values","operator"}; omit operator for Equals with one value or In with multiple values. Operators: Equals, NotEquals, In, NotIn, Gt, Lt, Contains, NotContains, Between, NotBetween. Duration Between values are [min,max,unit]; unit defaults to ms.""")]
    public string? Filters { get; set; }

    internal TraceExplorerSelection[] TraceSelections { get; set; } = [];

    internal TraceExplorerSpanFilter[] SpanFilterGroups { get; set; } = [];
}
