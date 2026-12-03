// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Tagging criteria returned by DPP backup-policy backup rules.
/// </summary>
public sealed record BackupPolicyDppTaggingCriteria(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? TagName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsDefault,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] long? TaggingPriority,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? Criteria);
