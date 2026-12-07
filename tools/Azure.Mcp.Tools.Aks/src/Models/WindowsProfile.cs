// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class WindowsProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AdminPassword { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AdminUsername { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("enableCSIProxy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableCsiProxy { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("gmsaProfile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WindowsGmsaProfile? GmsaProfile { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LicenseType { get; set; }
}
