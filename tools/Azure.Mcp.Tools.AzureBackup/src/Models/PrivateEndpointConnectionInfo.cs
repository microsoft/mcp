// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Summary of a Private Endpoint Connection attached to a Recovery Services vault.
/// Populated from either the vault properties (list path) or the tracked
/// <c>Microsoft.RecoveryServices/vaults/privateEndpointConnections</c> resource
/// (single-connection path).
/// </summary>
public sealed record PrivateEndpointConnectionInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PrivateEndpointId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? GroupIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ConnectionStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Description,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ActionsRequired);
