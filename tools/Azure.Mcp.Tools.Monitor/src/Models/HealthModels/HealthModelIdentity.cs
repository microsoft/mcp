// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// Managed identity configuration of an Azure Monitor Health Model.
/// </summary>
public sealed class HealthModelIdentity
{
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    [JsonPropertyName("principalId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PrincipalId { get; set; }

    [JsonPropertyName("tenantId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TenantId { get; set; }

    [JsonPropertyName("userAssignedIdentities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? UserAssignedIdentities { get; set; }
}
