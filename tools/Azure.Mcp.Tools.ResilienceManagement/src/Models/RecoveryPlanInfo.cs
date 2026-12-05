// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanInfo(
    string Id,
    string Name,
    string PlanType,
    string PlanDescription,
    string? ProvisioningState,
    string? PlanState,
    RecoveryPlanIdentityInfo? Identity,
    RecoveryPlanGroupInfo? DefaultGroup,
    IReadOnlyList<RecoveryPlanGroupInfo> AdditionalGroups);
