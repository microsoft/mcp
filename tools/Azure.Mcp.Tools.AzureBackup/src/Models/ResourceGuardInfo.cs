// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Represents a Microsoft.DataProtection/resourceGuards resource used to protect
/// backup vaults (both RSV and DPP) via Multi-User Authorization (MUA).
/// </summary>
public sealed record ResourceGuardInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string ResourceGroup,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] List<string> VaultCriticalOperationExclusionList,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] List<string> ProtectedOperations,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] Dictionary<string, string>? Tags = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProvisioningState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Description = null);
