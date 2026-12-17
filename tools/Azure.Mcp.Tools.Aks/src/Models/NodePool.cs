// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public class NodePool
{
    /// <summary> Name of the node pool (agent pool). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    /// <summary> Number of nodes in the pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Count { get; set; }

    /// <summary> VM size of the agent nodes. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? VmSize { get; set; }

    /// <summary> OS Disk size in GB. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? OsDiskSizeGB { get; set; }

    /// <summary> OS Disk type (Managed/Ephemeral). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OsDiskType { get; set; }

    /// <summary> Kubelet disk type (OS/Temp). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? KubeletDiskType { get; set; }

    /// <summary> Maximum pods per node. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? MaxPods { get; set; }

    /// <summary> Pool type (e.g., VirtualMachineScaleSets). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    /// <summary> Maximum node count when autoscaling is enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? MaxCount { get; set; }

    /// <summary> Minimum node count when autoscaling is enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? MinCount { get; set; }

    /// <summary> Whether cluster autoscaler is enabled for this pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableAutoScaling { get; set; }

    /// <summary> Scale down mode (e.g., Delete, Deallocate). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ScaleDownMode { get; set; }

    /// <summary> Provisioning state of the node pool resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningState { get; set; }

    /// <summary> Power state of the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NodePoolPowerState? PowerState { get; set; }

    /// <summary> Target orchestrator (Kubernetes) version. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OrchestratorVersion { get; set; }

    /// <summary> Current orchestrator (Kubernetes) version. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CurrentOrchestratorVersion { get; set; }

    /// <summary> Whether nodes have a public IP. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableNodePublicIP { get; set; }

    /// <summary> VMSS priority (e.g., Regular, Spot). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ScaleSetPriority { get; set; }

    /// <summary> VMSS eviction policy (e.g., Delete, Deallocate). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ScaleSetEvictionPolicy { get; set; }

    /// <summary> Node labels. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? NodeLabels { get; set; }

    /// <summary> Node taints. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? NodeTaints { get; set; }

    /// <summary> Pool mode (System/User). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Mode { get; set; }

    /// <summary> OS type of the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OsType { get; set; }

    /// <summary> OS SKU (e.g., Ubuntu, CBLMariner). </summary>
    [System.Text.Json.Serialization.JsonPropertyName("osSKU")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OsSKU { get; set; }

    /// <summary> Node image version. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NodeImageVersion { get; set; }

    /// <summary> Resource tags associated with the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? Tags { get; set; }

    /// <summary> Spot max price (use -1 for on-demand price). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public double? SpotMaxPrice { get; set; }

    /// <summary> Workload runtime (e.g., OCIContainer). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkloadRuntime { get; set; }

    /// <summary> Encryption at host enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableEncryptionAtHost { get; set; }

    /// <summary> Ultra SSD support enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableUltraSSD { get; set; }

    /// <summary> FIPS mode enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableFIPS { get; set; }

    /// <summary> Upgrade settings for the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NodePoolUpgradeSettings? UpgradeSettings { get; set; }

    /// <summary> Security profile for the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NodePoolSecurityProfile? SecurityProfile { get; set; }

    /// <summary> GPU profile settings for the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NodePoolGpuProfile? GpuProfile { get; set; }

    /// <summary> Additional network settings for the node pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public NodePoolNetworkProfile? NetworkProfile { get; set; }

    /// <summary> Pod subnet ARM ID. </summary>
    [System.Text.Json.Serialization.JsonPropertyName("podSubnetID")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PodSubnetId { get; set; }

    /// <summary> Node (and optionally pod) subnet ARM ID. </summary>
    [System.Text.Json.Serialization.JsonPropertyName("vnetSubnetID")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? VnetSubnetId { get; set; }
}

public sealed class NodePoolPowerState
{
    /// <summary> Power state code (e.g., Running, Stopped). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Code { get; set; }
}

public sealed class NodePoolSecurityProfile
{
    [System.Text.Json.Serialization.JsonPropertyName("enableVTPM")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableVTPM { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableSecureBoot { get; set; }
}

public sealed class NodePoolGpuProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Driver { get; set; }
}

public sealed class NodePoolUpgradeSettings
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? MaxSurge { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? MaxUnavailable { get; set; }
}

public sealed class NodePoolNetworkProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<PortRange>? AllowedHostPorts { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? ApplicationSecurityGroups { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("nodePublicIPTags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<IPTag>? NodePublicIPTags { get; set; }
}

public sealed class PortRange
{
    [System.Text.Json.Serialization.JsonPropertyName("portStart")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? StartPort { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("portEnd")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? EndPort { get; set; }
}

public sealed class IPTag
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? IpTagType { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Tag { get; set; }
}
