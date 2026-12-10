// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class WindowsGmsaProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DnsServer { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? RootDomainName { get; set; }
}

