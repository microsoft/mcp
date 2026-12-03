// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// A single policy rule (backup rule or retention rule) returned by DPP rule-based backup policies.
/// Properties are populated when supported by the rule type.
/// </summary>
public sealed record BackupPolicyDppRule(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ObjectType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsDefault,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DataStoreType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ScheduleTimeZone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? RepeatingTimeIntervals,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyDppTaggingCriteria>? TaggingCriteria,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyDppLifecycle>? Lifecycles);
