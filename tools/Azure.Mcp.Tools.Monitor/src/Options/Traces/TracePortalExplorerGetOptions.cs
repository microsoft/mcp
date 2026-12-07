// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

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

    [Option(Description = "Observed service.name span attribute. Matches span membership, not chosen-root identity.")]
    public string? Service { get; set; }

    [Option(Description = "Observed operation name. Matches a span in the same group as service/error filters, not necessarily the root.")]
    public string? Operation { get; set; }

    [Option(Description = "Strict trace-duration lower bound in milliseconds. Sub-nanosecond precision is floored.")]
    public decimal? MinDurationMs { get; set; }

    [Option(Description = "Match Error spans (true) or non-Error spans (false) in the same span group; false does not mean an error-free trace.")]
    public bool? HasError { get; set; }
}
