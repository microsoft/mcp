// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupVaultIdentityDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PrincipalId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? TenantId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<BackupVaultUserAssignedIdentity>? UserAssignedIdentities);
