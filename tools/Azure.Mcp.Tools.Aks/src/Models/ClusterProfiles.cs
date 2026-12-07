// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Aks.Models;

public sealed class AutoUpgradeProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? UpgradeChannel { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NodeOSUpgradeChannel { get; set; }
}

public sealed class ClusterSecurityProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AzureKeyVaultKms? AzureKeyVaultKms { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? CustomCATrustCertificates { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DefenderProfile? Defender { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ImageCleanerProfile? ImageCleaner { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkloadIdentityProfile? WorkloadIdentity { get; set; }
}

public sealed class ImageCleanerProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? IntervalHours { get; set; }
}

public sealed class WorkloadIdentityProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class AzureKeyVaultKms
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? KeyId { get; set; }
}

public sealed class DefenderProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LogAnalyticsWorkspaceResourceId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DefenderSecurityMonitoring? SecurityMonitoring { get; set; }
}

public sealed class DefenderSecurityMonitoring
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class ClusterStorageProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsiDriverProfile? BlobCSIDriver { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsiDriverProfile? DiskCSIDriver { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsiDriverProfile? FileCSIDriver { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SnapshotControllerProfile? SnapshotController { get; set; }
}

public sealed class CsiDriverProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class SnapshotControllerProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class ClusterMetricsProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CostAnalysisProfile? CostAnalysis { get; set; }
}

public sealed class CostAnalysisProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class ClusterNodeProvisioningProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Mode { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultNodePools { get; set; }
}

public sealed class ClusterBootstrapProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ArtifactSource { get; set; }
}

public sealed class AiToolchainOperatorProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class WorkloadAutoScalerProfile
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkloadAutoScalerKeda? Keda { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkloadAutoScalerVerticalPodAutoscaler? VerticalPodAutoscaler { get; set; }
}

public sealed class WorkloadAutoScalerKeda
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}

public sealed class WorkloadAutoScalerVerticalPodAutoscaler
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? Enabled { get; set; }
}
