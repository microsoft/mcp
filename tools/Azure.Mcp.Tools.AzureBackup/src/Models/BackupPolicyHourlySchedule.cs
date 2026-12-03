// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Hourly schedule window returned by RSV schedule-based backup policies.
/// </summary>
public sealed record BackupPolicyHourlySchedule(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? Interval,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ScheduleWindowStartTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? ScheduleWindowDurationInHours);
