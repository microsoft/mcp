// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>
/// Describes the current state of a Fabric long running operation.
/// Returned by GET /v1/operations/{operationId}.
/// </summary>
public sealed class OperationState
{
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; }

    [JsonPropertyName("percentComplete")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? PercentComplete { get; set; }

    [JsonPropertyName("createdTimeUtc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreatedTimeUtc { get; set; }

    [JsonPropertyName("lastUpdatedTimeUtc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LastUpdatedTimeUtc { get; set; }

    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OperationError? Error { get; set; }
}

/// <summary>
/// Error details returned when a long running operation fails.
/// </summary>
public sealed class OperationError
{
    [JsonPropertyName("errorCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("message")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Message { get; set; }
}
