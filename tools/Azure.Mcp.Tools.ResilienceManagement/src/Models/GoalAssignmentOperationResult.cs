// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record GoalAssignmentOperationResult(
    string ServiceGroup,
    string GoalAssignment,
    string? OperationId,
    string Status,
#pragma warning disable MSMCPJSON006 // Existing JSON contract; remove when migrated.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool HasCompleted);
#pragma warning restore MSMCPJSON006
