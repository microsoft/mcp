// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Sub-protection policy (Full, Differential, Incremental, or Log) returned by RSV workload backup policies.
/// </summary>
public sealed record BackupPolicySubProtection(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicySchedule? SchedulePolicy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyRetention? RetentionPolicy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyTiering>? TieringPolicies,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? SnapshotInstantRPRetentionRangeInDays);
