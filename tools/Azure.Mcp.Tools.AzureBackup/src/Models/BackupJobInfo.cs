// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupJobInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Operation,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? StartTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? EndTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DatasourceType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DatasourceName);
