// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

// This contract intentionally mirrors the currently supported Azure Backup SDK
// protected-item properties for RSV. Revisit it whenever Azure.ResourceManager
// SDK packages used by Azure Backup are upgraded.
/// <summary>
/// Workload-specific details returned by RSV protected-item APIs.
/// Properties are populated when supported by the protected-item workload type.
/// </summary>
public sealed record ProtectedItemDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupManagementType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? WorkloadType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? LastRecoverOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupSetName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? CreateMode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? DeferredDeletedOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsScheduledForDeferredDelete,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DeferredDeleteTimeRemaining,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsDeferredDeleteScheduleUpcoming,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsRehydrate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? ResourceGuardOperationRequests,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsArchiveEnabled,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? SoftDeleteRetentionPeriodInDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? SoftDeleteRetentionPeriod,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? VaultId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? FriendlyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? VirtualMachineId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectionStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectionState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? HealthStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<ProtectedItemHealthDetails>? HealthDetails,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyDictionary<string, ProtectedItemKpiHealthDetails>? KpisHealths,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? LastBackupStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectedItemDataId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? LastBackupOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? OldestRecoverOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? OldestRecoveryPointInVault,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? OldestRecoveryPointInArchive,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? NewestRecoveryPointInArchive,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? RecoveryPointCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsPolicyInconsistent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemExtendedProperties? ExtendedProperties);
