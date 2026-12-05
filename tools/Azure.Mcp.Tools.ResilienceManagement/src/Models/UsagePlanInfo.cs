// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record UsagePlanInfo(
    string Id,
    string Name,
    string ResourceType,
    string Location,
    IReadOnlyDictionary<string, string>? Tags = null,
    UsagePlanInfoProperties? Properties = null,
    UsagePlanInfoSystemData? SystemData = null);

public sealed record UsagePlanInfoProperties(
    string PlanType,
    string ProvisioningState);

public sealed record UsagePlanInfoSystemData(
    string CreatedAt,
    string CreatedBy,
    string LastModifiedAt,
    string LastModifiedBy);
