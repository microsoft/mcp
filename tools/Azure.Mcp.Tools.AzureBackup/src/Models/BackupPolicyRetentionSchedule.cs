// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// A single retention schedule (daily, weekly, monthly, or yearly) returned by RSV backup policies.
/// Properties are populated when supported by the retention schedule frequency.
/// </summary>
public sealed record BackupPolicyRetentionSchedule(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Frequency,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? RetentionScheduleFormatType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? RetentionTimes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? DurationCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DurationType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? DaysOfWeek,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? WeeksOfMonth,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? MonthsOfYear,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? DaysOfMonth);
