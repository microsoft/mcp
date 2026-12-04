// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class ResourceIdentity
{
    /// <summary> Identity type (e.g., SystemAssigned, UserAssigned). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    /// <summary> Principal ID of the identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PrincipalId { get; set; }

    /// <summary> Tenant ID associated with the identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TenantId { get; set; }
}

public sealed class ManagedIdentityReference
{
    /// <summary> Resource ID of the user-assigned identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceId { get; set; }

    /// <summary> Client ID of the identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ClientId { get; set; }

    /// <summary> Object ID of the identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ObjectId { get; set; }
}

