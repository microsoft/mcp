// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

/// <summary>
/// Collected query rows and retrieval status. Resume when a time or row budget stops retrieval.
/// </summary>
public sealed class TraceQueryResult
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string OperationId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Status { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public JsonElement? Payload { get; init; }

    public bool OutputLimitReached { get; init; }
}
