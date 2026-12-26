// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureBackup.Models;

namespace Azure.Mcp.Tools.AzureBackup.Services;

public interface IAzureBackupService
{
    // Vault operations
    Task<VaultCreateResult> CreateVaultAsync(string vaultName, string resourceGroup, string subscription, string vaultType, string location, string? sku = null, string? storageType = null, string? tenant = null, bool enablePublicNetworkAccess = false, CancellationToken cancellationToken = default);
    Task<BackupVaultInfo> GetVaultAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default, VaultExpand expand = VaultExpand.None);
    Task<List<BackupVaultInfo>> ListVaultsAsync(string subscription, string? resourceGroup = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default, VaultExpand expand = VaultExpand.None);
    Task<OperationResult> UpdateVaultAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? redundancy = null, string? softDelete = null, string? softDeleteRetentionDays = null, string? immutabilityState = null, string? identityType = null, string? userAssignedIdentity = null, string? publicNetworkAccess = null, string? tags = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Policy operations
    Task<BackupPolicyInfo> GetPolicyAsync(string vaultName, string resourceGroup, string subscription, string policyName, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<BackupPolicyInfo>> ListPoliciesAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> CreatePolicyAsync(Policy.PolicyCreateRequest request, string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdatePolicyAsync(Policy.PolicyUpdateRequest request, string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Protection operations
    Task<ProtectResult> ProtectItemAsync(string vaultName, string resourceGroup, string subscription, string datasourceId, string policyName, string? vaultType = null, string? containerName = null, string? datasourceType = null, string? aksLabelSelectors = null, string? aksIncludeClusterScopeResources = null, string? aksSnapshotResourceGroup = null, DiskExclusionSpec? diskExclusion = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<ProtectResult> UpdateProtectionAsync(string vaultName, string resourceGroup, string subscription, string datasourceId, string? policyName = null, DiskExclusionSpec? diskExclusion = null, string? vaultType = null, string? containerName = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<ProtectedItemInfo> GetProtectedItemAsync(string vaultName, string resourceGroup, string subscription, string protectedItemName, string? vaultType = null, string? containerName = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<ProtectedItemInfo>> ListProtectedItemsAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<ProtectableItemInfo>> ListProtectableItemsAsync(string vaultName, string resourceGroup, string subscription, string? workloadType = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> UndeleteProtectedItemAsync(string vaultName, string resourceGroup, string subscription, string datasourceId, string? vaultType = null, string? containerName = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Container operations (RSV only)
    Task<List<ProtectableContainerInfo>> ListAvailableContainersAsync(string vaultName, string resourceGroup, string subscription, string? filter = null, string? storageAccount = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task RefreshContainersAsync(string vaultName, string resourceGroup, string subscription, string? backupManagementType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<ContainerRegisterResult> RegisterContainerAsync(string vaultName, string resourceGroup, string subscription, string? storageAccount, string? vm, string? workloadType, bool acquireLock = true, string? tenant = null, CancellationToken cancellationToken = default);
    Task<InquireResult> InquireContainerAsync(string vaultName, string resourceGroup, string subscription, string? container = null, string? storageAccount = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Job operations
    Task<BackupContainerInfo?> GetContainerAsync(string vaultName, string resourceGroup, string subscription, string containerName, string? tenant = null, CancellationToken cancellationToken = default);

    Task<BackupJobInfo> GetJobAsync(string vaultName, string resourceGroup, string subscription, string jobId, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<BackupJobInfo>> ListJobsAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Recovery point operations
    Task<RecoveryPointInfo> GetRecoveryPointAsync(string vaultName, string resourceGroup, string subscription, string protectedItemName, string recoveryPointId, string? vaultType = null, string? containerName = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<RecoveryPointInfo>> ListRecoveryPointsAsync(string vaultName, string resourceGroup, string subscription, string protectedItemName, string? vaultType = null, string? containerName = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Backup status
    Task<BackupStatusResult> GetBackupStatusAsync(string datasourceId, string subscription, string location, string? tenant = null, CancellationToken cancellationToken = default);

    // Governance
    Task<List<UnprotectedResourceInfo>> FindUnprotectedResourcesAsync(string subscription, string? resourceTypeFilter = null, string? resourceGroup = null, string? tagFilter = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> ConfigureImmutabilityAsync(string vaultName, string resourceGroup, string subscription, AzureBackupImmutabilityState immutabilityState, AzureBackupImmutabilityType immutabilityType, int? immutabilityDurationDays = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> ConfigureSoftDeleteAsync(string vaultName, string resourceGroup, string subscription, AzureBackupSoftDeleteState softDeleteState, int softDeleteRetentionDays, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);

    // DR
    Task<OperationResult> ConfigureCrossRegionRestoreAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Security
    Task<OperationResult> ConfigureMultiUserAuthorizationAsync(string vaultName, string resourceGroup, string subscription, string resourceGuardId, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> DisableMultiUserAuthorizationAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> ConfigureEncryptionAsync(string vaultName, string resourceGroup, string subscription, string keyVaultUri, string keyName, string identityType, string? keyVersion = null, string? userAssignedIdentityId = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);

    // Resource Guard (Microsoft.DataProtection/resourceGuards) — protects RSV and DPP vaults via MUA.
    Task<ResourceGuardInfo> CreateResourceGuardAsync(string resourceGuardName, string resourceGroup, string subscription, string location, IReadOnlyList<string>? excludedOperations = null, IReadOnlyDictionary<string, string>? tags = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<ResourceGuardInfo> GetResourceGuardAsync(string resourceGuardName, string resourceGroup, string subscription, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<ResourceGuardInfo>> ListResourceGuardsAsync(string subscription, string? resourceGroup = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteResourceGuardAsync(string resourceGuardName, string resourceGroup, string subscription, string? tenant = null, CancellationToken cancellationToken = default);

    // Private endpoint operations (RSV only; DPP returns NotSupportedException)
    Task<PrivateEndpointConnectionInfo> CreatePrivateEndpointAsync(string vaultName, string resourceGroup, string subscription, string privateEndpointName, string vnetSubnetId, string groupId, string? location = null, bool autoApprove = false, string? privateDnsZoneIds = null, string? privateDnsZoneGroupName = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<PrivateEndpointConnectionInfo> GetPrivateEndpointAsync(string vaultName, string resourceGroup, string subscription, string privateEndpointConnectionName, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<List<PrivateEndpointConnectionInfo>> ListPrivateEndpointsAsync(string vaultName, string resourceGroup, string subscription, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<OperationResult> DeletePrivateEndpointAsync(string vaultName, string resourceGroup, string subscription, string privateEndpointConnectionName, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
    Task<PrivateEndpointConnectionInfo> SetPrivateEndpointConnectionStateAsync(string vaultName, string resourceGroup, string subscription, string privateEndpointConnectionName, PrivateEndpointConnectionAction action, string? description = null, string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
}
