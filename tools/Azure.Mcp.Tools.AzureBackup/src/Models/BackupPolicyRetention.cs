// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Retention policy details returned by RSV backup policies.
/// Properties are populated when supported by the retention policy type.
/// </summary>
public sealed record BackupPolicyRetention(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? RetentionPolicyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? SimpleRetentionDurationCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SimpleRetentionDurationType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyRetentionSchedule>? Schedules);
