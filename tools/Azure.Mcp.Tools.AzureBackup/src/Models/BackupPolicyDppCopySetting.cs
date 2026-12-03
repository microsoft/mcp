// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Target-data-store copy setting returned by DPP backup-policy retention lifecycles.
/// </summary>
public sealed record BackupPolicyDppCopySetting(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DataStoreType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? CopyAfterType);
