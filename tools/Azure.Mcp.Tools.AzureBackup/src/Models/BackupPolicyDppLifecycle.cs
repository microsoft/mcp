// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Source lifecycle (retention) rule returned by DPP backup-policy retention rules.
/// </summary>
public sealed record BackupPolicyDppLifecycle(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SourceDataStoreType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DeleteAfterDuration,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DeleteAfterType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupPolicyDppCopySetting>? TargetCopySettings);
