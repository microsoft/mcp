// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record UsagePlanEnrollmentInfo(
    string Id,
    string Name,
    UsagePlanEnrollmentInfoProperties? Properties = null,
    UsagePlanEnrollmentInfoSystemData? SystemData = null);

public sealed record UsagePlanEnrollmentInfoProperties(
    string ServiceGroupId,
    string ProvisioningState,
    UsagePlanEnrollmentInfoErrorDetails? ErrorDetails = null);

public sealed record UsagePlanEnrollmentInfoErrorDetails(
    string Code,
    string Message);

public sealed record UsagePlanEnrollmentInfoSystemData(
    string CreatedAt,
    string CreatedBy,
    string CreatedByType,
    string LastModifiedAt,
    string LastModifiedBy,
    string LastModifiedByType);
