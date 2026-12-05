// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record GoalAssignmentInfo(
    string Id,
    string Name,
    GoalAssignmentInfoProperties? Properties = null,
    GoalAssignmentInfoSystemData? SystemData = null);

public sealed record GoalAssignmentInfoProperties(
    string ProvisioningState,
    bool? RequireZonalResiliency = null,
    IReadOnlyList<GoalServiceLevelTargetInfo>? ServiceLevelResources = null,
    JsonElement? ErrorDetails = null);

public sealed record GoalAssignmentInfoSystemData(
    string CreatedAt,
    string CreatedBy,
    string CreatedByType,
    string LastModifiedAt,
    string LastModifiedBy,
    string LastModifiedByType);
