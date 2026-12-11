// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Aks.Commands.Cluster;
using Azure.Mcp.Tools.Aks.Commands.Nodepool;
using Azure.Mcp.Tools.Aks.Services;

namespace Azure.Mcp.Tools.Aks.Commands;

[JsonSerializable(typeof(Models.AiToolchainOperatorProfile))]
[JsonSerializable(typeof(AksAddonIdentityJson))]
[JsonSerializable(typeof(AksAddonProfileJson))]
[JsonSerializable(typeof(AksClusterNetworkProfileJson))]
[JsonSerializable(typeof(AksClusterPropertiesJson))]
[JsonSerializable(typeof(AksClusterResourceGraphResponse))]
[JsonSerializable(typeof(AksClusterSkuJson))]
[JsonSerializable(typeof(AksManagedOutboundIPsJson))]
[JsonSerializable(typeof(AksNetworkLoadBalancerProfileJson))]
[JsonSerializable(typeof(AksPowerStateJson))]
[JsonSerializable(typeof(Models.AutoUpgradeProfile))]
[JsonSerializable(typeof(Models.AzureKeyVaultKms))]
[JsonSerializable(typeof(Models.Cluster))]
[JsonSerializable(typeof(Models.ClusterBootstrapProfile))]
[JsonSerializable(typeof(ClusterGetCommand.ClusterGetCommandResult))]
[JsonSerializable(typeof(Models.ClusterMetricsProfile))]
[JsonSerializable(typeof(Models.ClusterNetworkLoadBalancerProfile))]
[JsonSerializable(typeof(Models.ClusterNetworkProfile))]
[JsonSerializable(typeof(Models.ClusterNodeProvisioningProfile))]
[JsonSerializable(typeof(Models.ClusterSecurityProfile))]
[JsonSerializable(typeof(Models.ClusterStorageProfile))]
[JsonSerializable(typeof(Models.CostAnalysisProfile))]
[JsonSerializable(typeof(Models.CsiDriverProfile))]
[JsonSerializable(typeof(Models.DefenderProfile))]
[JsonSerializable(typeof(Models.DefenderSecurityMonitoring))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, string>>))]
[JsonSerializable(typeof(Models.EffectiveOutboundIPReference))]
[JsonSerializable(typeof(Models.IPTag))]
[JsonSerializable(typeof(Models.ImageCleanerProfile))]
[JsonSerializable(typeof(Models.ManagedIdentityReference))]
[JsonSerializable(typeof(Models.NodePool))]
[JsonSerializable(typeof(Models.NodePoolGpuProfile))]
[JsonSerializable(typeof(Models.NodePoolNetworkProfile))]
[JsonSerializable(typeof(Models.NodePoolPowerState))]
[JsonSerializable(typeof(Models.NodePoolSecurityProfile))]
[JsonSerializable(typeof(Models.NodePoolUpgradeSettings))]
[JsonSerializable(typeof(NodepoolGetCommand.NodepoolGetCommandResult))]
[JsonSerializable(typeof(Models.OidcIssuerProfile))]
[JsonSerializable(typeof(Models.PortRange))]
[JsonSerializable(typeof(Models.ResourceIdentity))]
[JsonSerializable(typeof(Models.ServicePrincipalProfile))]
[JsonSerializable(typeof(Models.SnapshotControllerProfile))]
[JsonSerializable(typeof(Models.WindowsGmsaProfile))]
[JsonSerializable(typeof(Models.WindowsProfile))]
[JsonSerializable(typeof(Models.WorkloadAutoScalerKeda))]
[JsonSerializable(typeof(Models.WorkloadAutoScalerProfile))]
[JsonSerializable(typeof(Models.WorkloadAutoScalerVerticalPodAutoscaler))]
[JsonSerializable(typeof(Models.WorkloadIdentityProfile))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class AksJsonContext : JsonSerializerContext;
