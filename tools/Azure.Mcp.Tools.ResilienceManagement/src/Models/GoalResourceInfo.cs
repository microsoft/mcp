// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record GoalResourceInfo(
    string Id,
    string Name,
    GoalResourceInfoProperties? Properties = null,
    GoalResourceInfoSystemData? SystemData = null);

public sealed record GoalResourceInfoProperties(
    string ProvisioningState,
    string ResourceArmId,
    GoalResourceResiliencyInfo? ZonalResiliency = null);

public sealed record GoalResourceInfoSystemData(
    string CreatedAt,
    string CreatedBy,
    string CreatedByType,
    string LastModifiedAt,
    string LastModifiedBy,
    string LastModifiedByType);
