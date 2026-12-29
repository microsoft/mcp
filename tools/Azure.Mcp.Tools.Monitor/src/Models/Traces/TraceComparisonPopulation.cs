// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

public sealed class TraceComparisonPopulation()
{
    public string? Query { get; set; }

    public TraceQueryTimeRange? TimeRange { get; init; }

    public string? TraceId { get; set; }

    public string? Language { get; init; }

    public TraceQueryOptionsBody? Options { get; set; }
}
