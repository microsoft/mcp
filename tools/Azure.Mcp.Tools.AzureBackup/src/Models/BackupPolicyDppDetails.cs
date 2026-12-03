// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// DPP-specific details returned by Azure Backup backup-policy APIs.
/// </summary>
public sealed record BackupPolicyDppDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? DataSourceTypes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ObjectType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyDppRule>? Rules);
