// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// DPP-specific protected-item properties returned by Azure Backup backup-instance APIs.
/// </summary>
public sealed record ProtectedItemDppDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? FriendlyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? CurrentProtectionState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ValidationType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ObjectType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? ResourceGuardOperationRequests,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppDataSourceReference? DataSourceInfo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppDataSourceReference? DataSourceSetInfo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppPolicyInfo? PolicyInfo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppProtectionStatus? ProtectionStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppError? ResourceProtectionError,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DataSourceAuthCredentialsType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppIdentityDetails? IdentityDetails);
