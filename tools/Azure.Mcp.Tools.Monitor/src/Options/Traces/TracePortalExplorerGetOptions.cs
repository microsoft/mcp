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

    [Option(Description = """JSON-encoded string containing an array of same-span predicates. Use any observed field name, Equals or NotEquals, and one string value per predicate; e.g. [{"field":"http.route","operator":"Equals","values":["/checkout"]}].""")]
    public string? SpanFilters { get; set; }

    [Option(Description = "Strict trace-duration lower bound in milliseconds. Sub-nanosecond precision is floored.")]
    public decimal? MinDurationMs { get; set; }

    internal List<TraceExplorerSelection> SpanSelections { get; set; } = [];
}
