// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

public sealed class TraceQueryOptionsBody
{
    public required int MaxResults { get; init; }

    public bool? ResolveTraceLinks { get; init; }

    public bool? IncludeSamples { get; init; }

    public bool? IncludeRollups { get; init; }

    public string[]? ExcludeSubtreePrefixes { get; init; }

    public string[]? DeprioritizeSubtreePrefixes { get; init; }
}
