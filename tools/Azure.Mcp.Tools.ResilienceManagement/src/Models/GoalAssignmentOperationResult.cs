// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record GoalAssignmentOperationResult(
    string ServiceGroup,
    string GoalAssignment,
    string? OperationId,
    string Status,
    bool HasCompleted);
