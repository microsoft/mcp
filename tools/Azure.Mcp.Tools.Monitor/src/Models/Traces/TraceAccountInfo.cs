// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

/// <summary>
/// A distributed-tracing account: an Azure Monitor Workspace
/// (<c>Microsoft.Monitor/accounts</c>) that has been enabled for Trace Store by
/// creating the <c>traceContainers/default</c> sub-resource.
/// </summary>
public sealed class TraceAccountInfo
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Name { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string ResourceId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string ResourceGroup { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; init; }

    /// <summary>
    /// Retention window (in seconds) configured on the trace container.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? TraceDurationWindowInSeconds { get; init; }
}
