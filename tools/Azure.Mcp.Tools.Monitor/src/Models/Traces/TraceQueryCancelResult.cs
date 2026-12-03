// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

/// <summary>
/// Result of cancelling a running trace-query operation.
/// </summary>
public sealed class TraceQueryCancelResult
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string OperationId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Status { get; init; }
}
