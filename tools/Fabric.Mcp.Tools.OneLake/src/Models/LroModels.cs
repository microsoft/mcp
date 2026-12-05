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
    public string? Status { get; set; }

    public int? PercentComplete { get; set; }

    public string? CreatedTimeUtc { get; set; }

    public string? LastUpdatedTimeUtc { get; set; }

    public OperationError? Error { get; set; }
}

/// <summary>
/// Error details returned when a long running operation fails.
/// </summary>
public sealed class OperationError
{
    public string? ErrorCode { get; set; }

    public string? Message { get; set; }
}
