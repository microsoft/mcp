// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

// This contract intentionally mirrors the currently supported Azure Backup SDK
// protection-policy properties for RSV. Revisit it whenever Azure.ResourceManager
// SDK packages used by Azure Backup are upgraded.
/// <summary>
/// Workload-specific details returned by RSV backup-policy APIs.
/// Properties are populated when supported by the backup-policy workload type.
/// </summary>
public sealed record BackupPolicyDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupManagementType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? WorkloadType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? ProtectedItemsCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? ResourceGuardOperationRequests,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? TimeZone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SnapshotConsistencyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? InstantRPRetentionRangeInDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? InstantRPResourceGroupNamePrefix,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? InstantRPResourceGroupNameSuffix,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? MakePolicyConsistent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyWorkloadSettings? Settings,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicySchedule? SchedulePolicy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyRetention? RetentionPolicy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyTiering>? TieringPolicies,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicySubProtection>? SubProtectionPolicies);
