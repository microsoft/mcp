// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class OidcIssuerProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("issuerURL")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? IssuerUrl { get; set; }
}
