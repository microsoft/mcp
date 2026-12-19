// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public class Cluster
{
    /// <summary> Azure resource ID of the AKS cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    /// <summary> Name of the AKS cluster resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    /// <summary> ID of the Azure subscription containing the AKS cluster resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SubscriptionId { get; set; }

    /// <summary> Name of the resource group containing the AKS cluster resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroupName { get; set; }

    /// <summary> Azure geo-location where the AKS cluster resource lives. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    /// <summary> Kubernetes version of the AKS cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? KubernetesVersion { get; set; }

    /// <summary> Provisioning status of the AKS cluster resource. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningState { get; set; }

    /// <summary> Current power state of the AKS cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PowerState { get; set; }

    /// <summary> DNS prefix specified when creating the managed cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DnsPrefix { get; set; }

    /// <summary> FQDN for the master pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Fqdn { get; set; }

    /// <summary> Number of nodes in the default agent pool. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? NodeCount { get; set; }

    /// <summary> VM size of the agent nodes. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NodeVmSize { get; set; }

    /// <summary> Type of managed identity used by this managed cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? IdentityType { get; set; }

    /// <summary> Managed identity details of this managed cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ResourceIdentity? Identity { get; set; }

    /// <summary> Whether RBAC is enabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? EnableRbac { get; set; }

    /// <summary> Network plugin used for building the Kubernetes network. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkPlugin { get; set; }

    /// <summary> Network policy used for building the Kubernetes network. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NetworkPolicy { get; set; }

    /// <summary> Service CIDR for the Kubernetes service. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ServiceCidr { get; set; }

    /// <summary> DNS service IP address for the Kubernetes service. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DnsServiceIP { get; set; }

    /// <summary> SKU tier of this managed cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SkuTier { get; set; }

    /// <summary> SKU name of this managed cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SkuName { get; set; }

    /// <summary> Node resource group created by AKS. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NodeResourceGroup { get; set; }

    /// <summary> Maximum agent pools supported by the cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? MaxAgentPools { get; set; }

    /// <summary> Support plan for the cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SupportPlan { get; set; }

    /// <summary> Rich network profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterNetworkProfile? NetworkProfile { get; set; }

    /// <summary> Windows profile settings. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WindowsProfile? WindowsProfile { get; set; }

    /// <summary> Service principal profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ServicePrincipalProfile? ServicePrincipalProfile { get; set; }

    /// <summary> OIDC issuer profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OidcIssuerProfile? OidcIssuerProfile { get; set; }

    /// <summary> Cluster auto-upgrade profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AutoUpgradeProfile? AutoUpgradeProfile { get; set; }

    /// <summary> Cluster security profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterSecurityProfile? SecurityProfile { get; set; }

    /// <summary> Cluster storage profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterStorageProfile? StorageProfile { get; set; }

    /// <summary> Cluster metrics profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterMetricsProfile? MetricsProfile { get; set; }

    /// <summary> Cluster autoscaler profile key-values. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? AutoScalerProfile { get; set; }

    /// <summary> Node provisioning profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterNodeProvisioningProfile? NodeProvisioningProfile { get; set; }

    /// <summary> Bootstrap profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ClusterBootstrapProfile? BootstrapProfile { get; set; }

    /// <summary> Workload auto-scaler profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkloadAutoScalerProfile? WorkloadAutoScalerProfile { get; set; }

    /// <summary> AI toolchain operator profile. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AiToolchainOperatorProfile? AiToolchainOperatorProfile { get; set; }

    /// <summary> Add-on profiles keyed by add-on name (general string map per add-on). </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, IDictionary<string, string>>? AddonProfiles { get; set; }

    /// <summary> Identity profile references keyed by component name. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, ManagedIdentityReference>? IdentityProfile { get; set; }

    /// <summary> Whether local accounts are disabled. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? DisableLocalAccounts { get; set; }

    /// <summary> Unique resource UID returned by the service. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceUid { get; set; }

    /// <summary> Agent pool profiles for the cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<NodePool>? AgentPoolProfiles { get; set; }

    /// <summary> Resource tags associated with the cluster. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? Tags { get; set; }
}
