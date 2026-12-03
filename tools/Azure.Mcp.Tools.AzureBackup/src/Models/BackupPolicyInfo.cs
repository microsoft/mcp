// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupPolicyInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? DatasourceTypes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? ProtectedItemsCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ScheduleFrequency,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ScheduleTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? DailyRetentionDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyDetails? Details = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupPolicyDppDetails? DppDetails = null);
