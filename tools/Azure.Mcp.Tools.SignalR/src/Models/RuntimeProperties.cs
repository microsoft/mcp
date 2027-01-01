// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.SignalR.Models;

/// <summary>
/// Represents runtime-specific properties for a SignalR service.
/// </summary>
public sealed class RuntimeProperties
{
    /// <summary> The public external IP address. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ExternalIP { get; set; }

    /// <summary> The primary host name. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? HostName { get; set; }

    /// <summary> Network access control rules. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NetworkAcls? NetworkAcls { get; set; }

    /// <summary> The provisioning state of the resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningState { get; set; }

    /// <summary> Public network access setting. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PublicNetworkAccess { get; set; }

    /// <summary> Public port for client connections. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? PublicPort { get; set; }

    /// <summary> Server port for upstream connections. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? ServerPort { get; set; }

    /// <summary> Upstream forwarding templates. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<UpstreamTemplate>? UpstreamTemplates { get; set; }
}
