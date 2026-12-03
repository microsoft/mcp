// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupStatusResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DatasourceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectionStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? VaultId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? LastBackupTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? LastBackupStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? HealthStatus);
