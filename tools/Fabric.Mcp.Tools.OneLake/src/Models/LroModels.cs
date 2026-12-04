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
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? PercentComplete { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreatedTimeUtc { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LastUpdatedTimeUtc { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OperationError? Error { get; set; }
}

/// <summary>
/// Error details returned when a long running operation fails.
/// </summary>
public sealed class OperationError
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ErrorCode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Message { get; set; }
}
