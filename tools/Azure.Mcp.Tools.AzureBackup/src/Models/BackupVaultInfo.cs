// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupVaultInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceGroup,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SkuName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? StorageType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Redundancy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SoftDeleteState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? SoftDeleteRetentionDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ImmutabilityState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? IdentityType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IDictionary<string, string>? Tags,
    // Expanded fields (populated only when 'vault get --expand' selects them). All optional
    // and defaulted to null so existing callers and record construction remain backward compatible.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? MuaState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? MuaResourceGuardId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? CrossRegionRestoreState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? EncryptionState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? EncryptionKeyUri = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupVaultIdentityDetails? IdentityDetails = null);
