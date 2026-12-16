// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureBackup.Services;

namespace Azure.Mcp.Tools.AzureBackup.Options;

public static class AzureBackupOptionDefinitions
{
    internal const string Vault = "The name of the backup vault (Recovery Services vault or Backup vault). A full vault resource ID is also accepted; its resource group, subscription, and vault type must match the other options when they are supplied.";
    internal const string ContainerListAvailableFilter = "OData filter passed to the protectableContainers API. Defaults to \"backupManagementType eq 'AzureStorage'\" to list Azure File share storage accounts available for registration.";
    internal const string ContainerStorageAccount = "Optional storage account name or fully qualified ARM resource ID used to filter available Azure File share containers. Cannot be used with a non-AzureStorage --filter.";
    internal const string ContainerRegisterStorageAccount = "The Azure Storage account to register as an Azure File share backup container. Accepts a bare account name (assumed to live in the vault --resource-group) or a fully qualified ARM resource ID (e.g., '/subscriptions/.../providers/Microsoft.Storage/storageAccounts/{name}'). Mutually exclusive with --vm.";
    internal const string ContainerRegisterVm = "The Azure virtual machine hosting an in-guest workload (such as SQL Server) to register as a workload backup container. Accepts a bare VM name (assumed to live in the vault --resource-group) or a fully qualified ARM resource ID (e.g., '/subscriptions/.../providers/Microsoft.Compute/virtualMachines/{name}'). The VM must be in the same subscription and region as the vault; for availability groups on SQL Server 2022 and earlier, register the primary replica (and a secondary when the backup preference is Secondary Only). Requires --workload-type. Mutually exclusive with --storage-account.";
    internal const string ContainerRegisterWorkloadType = "The in-guest workload type running on the --vm. Currently only 'SQL' (SQL Server in Azure VM) is supported. Required with --vm; not valid with --storage-account.";
    internal const string ContainerAcquireLock = "Whether to acquire a management lock on the storage account when registering it as a backup container. Defaults to true, which prevents accidental deletion of a storage account that has protected file shares. Only valid with --storage-account.";
    internal const string InquireContainer = "The RSV protection container name to inquire (e.g., 'StorageContainer;Storage;{resource-group};{storage-account}'). Mutually exclusive with --storage-account.";
    internal const string InquireStorageAccount = "The Azure Storage account whose registered container should be inquired for backup-able file shares. Accepts a bare account name (assumed to live in the vault --resource-group) or a fully qualified ARM resource ID. Mutually exclusive with --container.";
    internal const string VaultType = "The type of backup vault: 'rsv' (Recovery Services vault) or 'dpp' (Backup vault / Data Protection). Auto-detected if omitted for existing vaults.";
    internal const string VaultExpand = "Comma-separated list of extra vault posture fields to include in 'vault get' output. Supported values: 'security' (encryption key URI and cross-region restore state; DPP vaults additionally return encryption state — RSV vaults omit it because the vault GET API does not return an explicit encryption state field), 'mua' (MUA / Resource Guard link), 'all'. Omit to preserve the default (unexpanded) response shape and avoid extra Resource Guard API calls.";
    internal const string ProtectedItem = "The name of the protected item or backup instance.";
    internal const string Container = "The RSV protection container name (for example, 'IaasVMContainer;iaasvmcontainerv2;{resource-group};{vm-name}'). Only applicable for Recovery Services vaults. For 'protecteditem get' and 'recoverypoint get', a VM or storage account name is also accepted and is resolved to the full container name.";
    internal const string ContainerGetContainer = "The RSV protection container name to look up (e.g., 'StorageContainer;Storage;{resource-group};{storage-account}' for Azure File share containers or 'IaasVMContainer;iaasvmcontainerv2;{resource-group};{vm-name}' for IaaS VM containers). Mutually exclusive with --storage-account.";
    internal const string ContainerGetStorageAccount = "The Azure Storage account name or ARM resource ID to look up. When a bare account name is provided, the storage account is assumed to live in the vault resource group specified by --resource-group. For an ARM resource ID, the storage account resource group is read from the ID and may differ from the vault resource group. The RSV protection container name is derived automatically. Mutually exclusive with --container.";
    internal const string BackupManagementType = "Backup management type to discover. Allowed: 'AzureStorage' (default, for Azure File shares), 'AzureIaasVM' (Azure VMs), or 'AzureWorkload' (in-guest workloads such as SQL and SAP).";
    internal const string Policy = "The name of the backup policy.";
    internal const string Location = "The Azure region (e.g., 'eastus', 'westus2').";
    internal const string DatasourceId = "The datasource identifier. For VM/FileShare/DPP workloads, use the ARM resource ID (e.g., '/subscriptions/.../virtualMachines/myvm'). For RSV in-guest workloads (SQL/SAPHANA), use the protectable item name from 'protectableitem list' (e.g., 'SAPHanaDatabase;instance;dbname').";
    internal const string ImmutabilityState = "Vault immutability state. 'Locked' is IRREVERSIBLE - once locked, immutability cannot be disabled. 'Enabled' is a backward-compatible alias for 'Unlocked'.";
    internal const string ImmutabilityType = "Immutability duration mode. 'AsPerPolicy' derives retention from the backup policy. 'TimeBased' pins retention to a fixed number of days from '--immutability-duration-days'. Ignored by the service when '--immutability-state' is 'Disabled'.";
    internal const string ImmutabilityDurationDays = "Fixed immutability duration in days (30-36135). Required when '--immutability-type' is 'TimeBased'; ignored when 'AsPerPolicy'.";
    internal const string SoftDelete = "Vault soft delete state. 'Off' disables soft delete. 'On' enables soft delete for the configured retention period. 'AlwaysOn' is IRREVERSIBLE - once set, soft delete cannot be disabled.";
    internal const string SoftDeleteRetentionDays = "Soft delete retention period in days (14-180). Required - the Recovery Services API rejects state-only updates on api-version 2026-02-01 and later.";
    internal const string WorkloadType = "Workload type: VM, SQL, SAPHANA, SAPASE, AzureFileShare (RSV types); AzureDisk, AzureBlob, AKS, ElasticSAN, PostgreSQLFlexible, ADLS, CosmosDB (DPP types). Also accepts aliases like AzureVM, SQLDatabase, etc.";
    // RSV-only alias set accepted by 'protectableitem list', validated by WorkloadTypeNormalizer.
    // Distinct from the policy-create/protect WorkloadType above, which also covers DPP workloads.
    internal const string ProtectableItemWorkloadType = $"Filter by workload type. Supported values (case-insensitive): {WorkloadTypeNormalizer.SupportedTokensDescription}.";
    public const string WorkloadTypeName = "workload-type";
    internal const string DailyRetentionDays = "Daily recovery point retention in days (Azure VM: 7-9999). Defaults to datasource-specific value if omitted.";
    public const string DailyRetentionDaysName = "daily-retention-days";

    // Policy create  -  common schedule flags (new in policy create overhaul)
    public const string ScheduleFrequencyName = "schedule-frequency";
    public const string ScheduleDaysOfWeekName = "schedule-days-of-week";

    // Policy create  -  retention flags (new in policy create overhaul)
    public const string WeeklyRetentionWeeksName = "weekly-retention-weeks";
    public const string MonthlyRetentionMonthsName = "monthly-retention-months";
    public const string MonthlyRetentionWeekOfMonthName = "monthly-retention-week-of-month";
    public const string MonthlyRetentionDaysOfWeekName = "monthly-retention-days-of-week";
    public const string MonthlyRetentionDaysOfMonthName = "monthly-retention-days-of-month";
    public const string YearlyRetentionYearsName = "yearly-retention-years";
    public const string YearlyRetentionMonthsName = "yearly-retention-months";
    public const string YearlyRetentionWeekOfMonthName = "yearly-retention-week-of-month";
    public const string YearlyRetentionDaysOfWeekName = "yearly-retention-days-of-week";
    public const string YearlyRetentionDaysOfMonthName = "yearly-retention-days-of-month";
    public const string ArchiveTierAfterDaysName = "archive-tier-after-days";
    public const string ArchiveTierModeName = "archive-tier-mode";

    // Policy create  -  RSV-VM only flags
    public const string PolicySubTypeName = "policy-sub-type";
    public const string InstantRpRetentionDaysName = "instant-rp-retention-days";
    public const string InstantRpResourceGroupName = "instant-rp-resource-group";
    public const string SnapshotConsistencyName = "snapshot-consistency";

    // Policy create  -  RSV-VmWorkload (SQL / SAPHANA / SAPASE) flags
    public const string FullScheduleFrequencyName = "full-schedule-frequency";
    public const string FullScheduleDaysOfWeekName = "full-schedule-days-of-week";
    public const string DifferentialScheduleDaysOfWeekName = "differential-schedule-days-of-week";
    public const string DifferentialRetentionDaysName = "differential-retention-days";
    public const string IncrementalScheduleDaysOfWeekName = "incremental-schedule-days-of-week";
    public const string IncrementalRetentionDaysName = "incremental-retention-days";
    public const string LogFrequencyMinutesName = "log-frequency-minutes";
    public const string LogRetentionDaysName = "log-retention-days";
    public const string IsCompressionName = "is-compression";
    public const string IsSqlCompressionName = "is-sql-compression";

    // Policy create  -  Stage 2 expansion flags
    // RSV VM Smart Tier (ML-based archive recommendation)
    public const string SmartTierName = "smart-tier";
    // RSV SAPHANA snapshot/instance backups
    public const string EnableSnapshotBackupName = "enable-snapshot-backup";
    public const string SnapshotInstantRpRetentionDaysName = "snapshot-instant-rp-retention-days";
    public const string SnapshotInstantRpResourceGroupName = "snapshot-instant-rp-resource-group";
    // DPP Disk vault tier copy
    public const string EnableVaultTierCopyName = "enable-vault-tier-copy";
    public const string VaultTierCopyAfterDaysName = "vault-tier-copy-after-days";
    // DPP Blob/ADLS backup mode (Continuous vs Vaulted)
    public const string BackupModeName = "backup-mode";
    // DPP PITR retention for continuous Blob/ADLS
    public const string PitrRetentionDaysName = "pitr-retention-days";
    // RSV policy-level tags
    public const string PolicyTagsName = "policy-tags";

    // vault privateendpoint  -  RSV private endpoint (v2 experience) options
    internal const string PrivateEndpointName = "Name of the Private Endpoint (or Private Endpoint Connection) resource.";
    internal const string PrivateEndpointVnetSubnetId = "ARM resource ID of the VNet subnet where the Private Endpoint will be created (must be Microsoft.Network/virtualNetworks/subnets and have privateEndpointNetworkPolicies=Disabled).";
    internal const string PrivateEndpointGroupId = "Target sub-resource group ID. Allowed: 'AzureBackup' (primary region, default) or 'AzureBackup_secondary' (paired region, used for Cross-Region Restore).";
    internal const string PrivateEndpointLocation = "Azure region for the Private Endpoint resource. Defaults to the vault region.";
    internal const string PrivateEndpointAutoApprove = "When true, auto-approve the Private Endpoint Connection after creation (requires Microsoft.RecoveryServices/vaults/privateEndpointConnectionsApproval/action).";
    internal const string PrivateEndpointDescription = "Optional description passed to the vault owner when approving or rejecting the connection.";
    internal const string PrivateEndpointAction = "Decision to apply to the pending Private Endpoint Connection: 'approve' or 'reject'.";
    internal const string PrivateEndpointDnsZoneIds = "Optional comma-separated ARM resource IDs of the private DNS zones to integrate with the Private Endpoint for name resolution (e.g., '/subscriptions/.../providers/Microsoft.Network/privateDnsZones/privatelink.<geo>.backup.windowsazure.com'). For full Backup private connectivity you typically link three zones: the backup zone plus 'privatelink.blob.core.windows.net' and 'privatelink.queue.core.windows.net'. When omitted, no private DNS zone group is created and DNS must be configured separately.";
    internal const string PrivateEndpointDnsZoneGroupName = "Name of the private DNS zone group created on the Private Endpoint when --private-dns-zone-ids is supplied. Defaults to 'default'.";

    // vault update  -  identity + networking options
    internal const string VaultUpdateIdentityType = "Managed identity type: 'SystemAssigned', 'UserAssigned', 'SystemAssigned,UserAssigned', or 'None'. When the type includes 'UserAssigned', supply one or more identities with --user-assigned-identity.";
    internal const string VaultUpdateUserAssignedIdentity = "Comma-separated ARM resource IDs of the user-assigned managed identities to associate with the vault (e.g., '/subscriptions/.../providers/Microsoft.ManagedIdentity/userAssignedIdentities/{name}'). Required when --identity-type includes 'UserAssigned'; ignored when the type is 'SystemAssigned' or 'None'.";
    internal const string VaultUpdatePublicNetworkAccess = "Controls inbound access from public networks: 'Enabled' allows access over public endpoints; 'Disabled' denies public access and requires Private Endpoints. Only supported for Recovery Services vaults (RSV).";

    // Selective Disk Backup (IaaS VM only) - see https://learn.microsoft.com/azure/backup/selective-disk-backup-restore
    internal const string DiskListSetting = "Disk exclusion mode for IaaS VM backup: 'include' (back up only the LUNs in --disks-list), 'exclude' (back up all disks except the LUNs in --disks-list), or 'resetexclusionsettings' (remove any selective disk configuration and back up all disks). Only supported for RSV IaaS VM protected items.";
    internal const string DisksList = "Comma-separated data disk LUNs (non-negative integers, e.g. '0,1,3') to include or exclude based on --disk-list-setting. Ignored when --disk-list-setting is 'resetexclusionsettings' or when --exclude-all-data-disks is true.";
    internal const string ExcludeAllDataDisks = "When true, back up only the OS disk and exclude every data disk. Overrides --disks-list. Only supported for RSV IaaS VM protected items.";
}
