// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Schedule policy details returned by RSV backup policies.
/// Properties are populated when supported by the schedule policy type.
/// </summary>
public sealed record BackupPolicySchedule(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SchedulePolicyType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ScheduleRunFrequency,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? ScheduleRunDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? ScheduleRunTimes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? ScheduleWeeklyFrequency,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyHourlySchedule? HourlySchedule);
