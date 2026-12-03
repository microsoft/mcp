// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupVaultUserAssignedIdentity(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string ResourceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PrincipalId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ClientId);
