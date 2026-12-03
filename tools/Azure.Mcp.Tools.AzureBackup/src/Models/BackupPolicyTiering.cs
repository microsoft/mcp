// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Tiering policy details returned by RSV backup policies, keyed by the source recovery-point tier.
/// </summary>
public sealed record BackupPolicyTiering(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string SourceTier,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? TieringMode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? DurationValue,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DurationType);
