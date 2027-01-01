// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class ClusterNetworkProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkPlugin { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkPluginMode { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkPolicy { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkDataplane { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LoadBalancerSku { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterNetworkLoadBalancerProfile? LoadBalancerProfile { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PodCidr { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ServiceCidr { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DnsServiceIP { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OutboundType { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? PodCidrs { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? ServiceCidrs { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? IpFamilies { get; set; }
}

public sealed class ClusterNetworkLoadBalancerProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? ManagedOutboundIPCount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<EffectiveOutboundIPReference>? EffectiveOutboundIPs { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? BackendPoolType { get; set; }
}

public sealed class EffectiveOutboundIPReference
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }
}

