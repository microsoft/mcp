// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class ServicePrincipalProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ClientId { get; set; }

    /// <summary>
    /// Secret associated with the service principal. Typically not returned by GET operations.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Secret { get; set; }
}
