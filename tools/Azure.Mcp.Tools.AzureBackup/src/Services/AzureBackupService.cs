// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Identity;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.ResourceManager.DataProtectionBackup;
using Azure.ResourceManager.DataProtectionBackup.Models;
using Azure.ResourceManager.RecoveryServicesBackup;
using Azure.ResourceManager.RecoveryServicesBackup.Models;
using Azure.ResourceManager.Resources;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;

using SdkBackupStatusResult = Azure.ResourceManager.RecoveryServicesBackup.Models.BackupStatusResult;

namespace Azure.Mcp.Tools.AzureBackup.Services;

public sealed partial class AzureBackupService(IRsvBackupOperations rsvOps, IDppBackupOperations dppOps, IAzureService azureService, ILogger<AzureBackupService> logger)
    : BaseAzureService(azureService), IAzureBackupService
{
    /// <summary>
    /// NEW-3 fix: resolve subscription name -> GUID before passing through to ops layers that
    /// build ARM <see cref="ResourceIdentifier"/> instances. The Azure SDK accepts any string
    /// when constructing identifiers but later throws <see cref="FormatException"/> from
    /// <c>Azure.Core.ResourceIdentifier.SubscriptionId</c> when the value is not a Guid.
    /// This preserves the documented contract that <c>--subscription</c> accepts both IDs and names.
    /// </summary>
    private async Task<string> ResolveSubscriptionIdAsync(
        string subscription, string? tenant, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(subscription, out _))
        {
            return subscription;
        }

        var resource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
        return resource.Data.SubscriptionId;
    }

    /// <summary>
    /// NEW-1 fix: when both RSV and DPP vault listings fail, surface a single meaningful
    /// exception rather than an opaque <see cref="AggregateException"/>. Selection order:
    /// <list type="number">
    /// <item>A <see cref="RequestFailedException"/> from either side (BUG-A) so the HTTP status is preserved.</item>
    /// <item>An <see cref="AuthenticationFailedException"/> (including <see cref="CredentialUnavailableException"/>)
    /// from either side, rethrown unchanged so the caller gets a 401 and sign-in guidance (NEW-7).</item>
    /// <item>The original exception when both sides failed with the same exception type (NEW-7).</item>
    /// <item>Otherwise an <see cref="InvalidOperationException"/> combining both inner messages.</item>
    /// </list>
    /// Callers must throw the result with <see cref="ExceptionDispatchInfo.Throw(Exception)"/> so an
    /// original inner exception keeps its stack trace.
    /// </summary>
    private static Exception BuildBothVaultListingsFailedException(
        AggregateException rsvFault,
        AggregateException dppFault,
        string operationDescription)
    {
        var rsvInner = rsvFault.Flatten().InnerExceptions.FirstOrDefault() ?? rsvFault;
        var dppInner = dppFault.Flatten().InnerExceptions.FirstOrDefault() ?? dppFault;

        var combinedMessage =
            $"Both RSV and DPP {operationDescription} failed. " +
            $"RSV error: {rsvInner.GetType().Name}: {rsvInner.Message} " +
            $"DPP error: {dppInner.GetType().Name}: {dppInner.Message}";

        // BUG-A fix (extends NEW-5): prefer RequestFailedException from EITHER side, not
        // only when both sides are RFE. Real telemetry showed cases where RSV reported a
        // clean 422/403 while DPP raised a non-Azure exception (e.g. an SDK deserialization
        // error). The old code fell through to InvalidOperationException, which the
        // classifier buckets as an MCP bug. Preferring the RFE side keeps the classifier
        // in the AzureService bucket and preserves the original HTTP status.
        var rsvRfe = rsvInner as RequestFailedException;
        var dppRfe = dppInner as RequestFailedException;
        if (rsvRfe is not null || dppRfe is not null)
        {
            // Prefer the side that reports a non-zero HTTP status so the surfaced status is meaningful.
            var primary = (rsvRfe?.Status is > 0) ? rsvRfe
                : (dppRfe?.Status is > 0) ? dppRfe
                : rsvRfe ?? dppRfe!;
            return new RequestFailedException(primary!.Status, combinedMessage, primary.ErrorCode, primary);
        }

        // NEW-7: both sides commonly fail with the same sign-in error when no credential is
        // available. Wrapping it in InvalidOperationException produced a 422 that hid the
        // actionable "run az login" guidance and was misclassified as a tool bug.
        if (rsvInner is AuthenticationFailedException rsvAuth)
        {
            return rsvAuth;
        }

        if (dppInner is AuthenticationFailedException dppAuth)
        {
            return dppAuth;
        }

        if (rsvInner.GetType() == dppInner.GetType())
        {
            return rsvInner;
        }

        return new InvalidOperationException(combinedMessage, rsvInner);
    }

    /// <summary>
    /// Resource types that Azure Backup can protect.
    /// RSV: IaasVM, SQL-in-IaasVM (workload on VM), SAP HANA (workload on VM), SAP ASE (workload on VM), Azure FileShare.
    /// DPP: Disk, Blob, AKS, ElasticSAN, ADLS, PostgreSQL Flexible, CosmosDB.
    /// Note: SQL/SAP HANA/SAP ASE are in-guest workloads on VMs discovered via RSV
    /// protectable-items enrichment (Step 4), not via ARM resource enumeration.
    /// Blob and ADLS share the storageAccounts ARM type.
    /// ElasticSAN backup DatasourceId is at the volume-group level.
    /// </summary>
    private static readonly string[] s_protectableResourceTypes =
    [
        "Microsoft.Compute/virtualMachines",
        "Microsoft.Storage/storageAccounts",
        "Microsoft.DBforPostgreSQL/flexibleServers",
        "Microsoft.ContainerService/managedClusters",
        "Microsoft.Compute/disks",
        "Microsoft.ElasticSan/elasticSans/volumeGroups",
        "Microsoft.DocumentDB/databaseAccounts"
    ];
    public async Task<VaultCreateResult> CreateVaultAsync(
        string vaultName, string resourceGroup, string subscription, string vaultType,
        string location, string? sku, string? storageType, string? tenant,
        bool enablePublicNetworkAccess = false, CancellationToken cancellationToken = default)
    {
        // Perform validations that don't require a network call first so invalid input
        // fails fast without going through ResolveSubscriptionIdAsync (which may call ARM).
        VaultTypeResolver.ValidateVaultType(vaultType);
        if (enablePublicNetworkAccess && !VaultTypeResolver.IsRsv(vaultType))
        {
            throw new ArgumentException("Public network access configuration is only supported for Recovery Services vaults.", nameof(enablePublicNetworkAccess));
        }
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(vaultType)
            ? await rsvOps.CreateVaultAsync(vaultName, resourceGroup, subscription, location, sku, storageType, tenant, enablePublicNetworkAccess, cancellationToken)
            : await dppOps.CreateVaultAsync(vaultName, resourceGroup, subscription, location, sku, storageType, tenant, cancellationToken);
    }

    public async Task<BackupVaultInfo> GetVaultAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken,
        VaultExpand expand = VaultExpand.None)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        if (VaultTypeResolver.IsVaultTypeSpecified(vaultType))
        {
            return VaultTypeResolver.IsRsv(vaultType)
                ? await rsvOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken, expand)
                : await dppOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken, expand);
        }

        return await AutoDetectAndExecuteAsync(
            () => rsvOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken, expand),
            () => dppOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken, expand),
            vaultName);
    }

    public async Task<List<BackupVaultInfo>> ListVaultsAsync(
        string subscription, string? resourceGroup, string? vaultType, string? tenant,
        CancellationToken cancellationToken,
        VaultExpand expand = VaultExpand.None)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        List<BackupVaultInfo> FilterByResourceGroup(List<BackupVaultInfo> vaults) =>
            string.IsNullOrEmpty(resourceGroup)
                ? vaults
                : vaults.Where(v => string.Equals(v.ResourceGroup, resourceGroup, StringComparisons.ResourceGroup)).ToList();

        if (VaultTypeResolver.IsRsv(vaultType))
        {
            return FilterByResourceGroup(await rsvOps.ListVaultsAsync(subscription, tenant, cancellationToken, expand));
        }

        if (VaultTypeResolver.IsDpp(vaultType))
        {
            return FilterByResourceGroup(await dppOps.ListVaultsAsync(subscription, tenant, cancellationToken, expand));
        }

        var rsvTask = rsvOps.ListVaultsAsync(subscription, tenant, cancellationToken, expand);
        var dppTask = dppOps.ListVaultsAsync(subscription, tenant, cancellationToken, expand);

        try
        {
            await Task.WhenAll(rsvTask, dppTask);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Individual task results are inspected below
        }

        var merged = new List<BackupVaultInfo>();

        if (rsvTask.IsCompletedSuccessfully)
        {
            merged.AddRange(rsvTask.Result);
        }
        else if (rsvTask.IsFaulted)
        {
            logger.LogWarning(rsvTask.Exception, "Failed to list Recovery Services vaults. DPP results will still be returned.");
        }

        if (dppTask.IsCompletedSuccessfully)
        {
            merged.AddRange(dppTask.Result);
        }
        else if (dppTask.IsFaulted)
        {
            logger.LogWarning(dppTask.Exception, "Failed to list Data Protection vaults. RSV results will still be returned.");
        }

        if (rsvTask.IsFaulted && dppTask.IsFaulted)
        {
            ExceptionDispatchInfo.Throw(BuildBothVaultListingsFailedException(rsvTask.Exception!, dppTask.Exception!, "vault listing"));
        }

        return FilterByResourceGroup(merged);
    }

    public async Task<ProtectResult> ProtectItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string datasourceId, string policyName, string? vaultType,
        string? containerName, string? datasourceType,
        string? aksLabelSelectors, string? aksIncludeClusterScopeResources,
        string? aksSnapshotResourceGroup,
        DiskExclusionSpec? diskExclusion,
        string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        if (VaultTypeResolver.IsRsv(resolvedType))
        {
            return await rsvOps.ProtectItemAsync(vaultName, resourceGroup, subscription, datasourceId, policyName, containerName, datasourceType, diskExclusion, tenant, cancellationToken);
        }

        if (diskExclusion is not null && diskExclusion.HasAnyValue)
        {
            throw new ArgumentException(
                "Selective disk backup (--disk-list-setting, --disks-list, --exclude-all-data-disks) is only supported for RSV (Recovery Services vault) IaaS VM protected items. " +
                "See https://learn.microsoft.com/azure/backup/selective-disk-backup-restore for details.");
        }

        return await dppOps.ProtectItemAsync(vaultName, resourceGroup, subscription, datasourceId, policyName, datasourceType, aksLabelSelectors, aksIncludeClusterScopeResources, aksSnapshotResourceGroup, tenant, cancellationToken);
    }

    public async Task<ProtectResult> UpdateProtectionAsync(
        string vaultName, string resourceGroup, string subscription,
        string datasourceId, string? policyName,
        DiskExclusionSpec? diskExclusion,
        string? vaultType, string? containerName,
        string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        if (!VaultTypeResolver.IsRsv(resolvedType))
        {
            throw new NotSupportedException(
                "The 'protecteditem update-protection' command is only supported for RSV (Recovery Services vault) IaaS VM protected items. " +
                "For DPP (Backup vault) instances, delete and recreate the protection to change policy or disk exclusion settings.");
        }

        return await rsvOps.UpdateProtectionAsync(vaultName, resourceGroup, subscription, datasourceId, policyName, diskExclusion, containerName, tenant, cancellationToken);
    }

    public async Task<ProtectedItemInfo> GetProtectedItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? vaultType, string? containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.GetProtectedItemAsync(vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken)
            : await dppOps.GetProtectedItemAsync(vaultName, resourceGroup, subscription, protectedItemName, tenant, cancellationToken);
    }

    public async Task<List<ProtectedItemInfo>> ListProtectedItemsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken)
            : await dppOps.ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<OperationResult> UndeleteProtectedItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string datasourceId, string? vaultType, string? containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.UndeleteProtectedItemAsync(vaultName, resourceGroup, subscription, datasourceId, containerName, tenant, cancellationToken)
            : await dppOps.UndeleteProtectedItemAsync(vaultName, resourceGroup, subscription, datasourceId, tenant, cancellationToken);
    }

    public async Task<BackupPolicyInfo> GetPolicyAsync(
        string vaultName, string resourceGroup, string subscription,
        string policyName, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.GetPolicyAsync(vaultName, resourceGroup, subscription, policyName, tenant, cancellationToken)
            : await dppOps.GetPolicyAsync(vaultName, resourceGroup, subscription, policyName, tenant, cancellationToken);
    }

    public async Task<List<BackupPolicyInfo>> ListPoliciesAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.ListPoliciesAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken)
            : await dppOps.ListPoliciesAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<BackupContainerInfo?> GetContainerAsync(
        string vaultName, string resourceGroup, string subscription,
        string containerName, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, null, tenant, cancellationToken);

        if (VaultTypeResolver.IsDpp(resolvedType))
        {
            throw new NotSupportedException(
                "Backup vaults (DPP) do not use protection containers. This command is only supported for Recovery Services vaults (RSV).");
        }

        return await rsvOps.GetContainerAsync(vaultName, resourceGroup, subscription, containerName, tenant, cancellationToken);
    }
    public async Task<BackupJobInfo> GetJobAsync(
        string vaultName, string resourceGroup, string subscription,
        string jobId, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        // NEW-6: accept a GUID or a full ARM job resource ID. A full ID can also identify the vault type.
        var jobValidation = new ValidationResult();
        var jobReference = BackupJobIdParser.Parse(jobId, subscription, vaultName, resourceGroup, vaultType, jobValidation);
        ThrowIfInvalid(jobValidation);

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        BackupJobIdParser.ValidateSubscription(jobReference!, subscription, jobValidation);
        ThrowIfInvalid(jobValidation);

        var resolvedType = await ResolveVaultTypeAsync(
            vaultName, resourceGroup, subscription,
            string.IsNullOrEmpty(vaultType) ? jobReference!.VaultType : vaultType,
            tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.GetJobAsync(vaultName, resourceGroup, subscription, jobReference!.JobName, tenant, cancellationToken)
            : await dppOps.GetJobAsync(vaultName, resourceGroup, subscription, jobReference!.JobName, tenant, cancellationToken);
    }

    private static void ThrowIfInvalid(ValidationResult validationResult)
    {
        if (!validationResult.IsValid)
        {
            throw new CommandValidationException(validationResult.GetErrorMessage('\n'))
            {
                TelemetrySafeMessage = validationResult.TelemetrySafeMessage
            };
        }
    }

    public async Task<List<BackupJobInfo>> ListJobsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.ListJobsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken)
            : await dppOps.ListJobsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<RecoveryPointInfo> GetRecoveryPointAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string recoveryPointId, string? vaultType,
        string? containerName, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.GetRecoveryPointAsync(vaultName, resourceGroup, subscription, protectedItemName, recoveryPointId, containerName, tenant, cancellationToken)
            : await dppOps.GetRecoveryPointAsync(vaultName, resourceGroup, subscription, protectedItemName, recoveryPointId, tenant, cancellationToken);
    }

    public async Task<List<RecoveryPointInfo>> ListRecoveryPointsAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? vaultType, string? containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);

        return VaultTypeResolver.IsRsv(resolvedType)
            ? await rsvOps.ListRecoveryPointsAsync(vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken)
            : await dppOps.ListRecoveryPointsAsync(vaultName, resourceGroup, subscription, protectedItemName, tenant, cancellationToken);
    }


    public async Task<OperationResult> UpdateVaultAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? redundancy, string? softDelete,
        string? softDeleteRetentionDays, string? immutabilityState,
        string? identityType, string? userAssignedIdentity, string? publicNetworkAccess,
        string? tags, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.UpdateVaultAsync(vaultName, resourceGroup, subscription, redundancy, softDelete, softDeleteRetentionDays, immutabilityState, identityType, userAssignedIdentity, publicNetworkAccess, tags, tenant, cancellationToken)
            : await dppOps.UpdateVaultAsync(vaultName, resourceGroup, subscription, redundancy, softDelete, softDeleteRetentionDays, immutabilityState, identityType, userAssignedIdentity, publicNetworkAccess, tags, tenant, cancellationToken);
    }

    public async Task<OperationResult> CreatePolicyAsync(
        Policy.PolicyCreateRequest request,
        string vaultName, string resourceGroup, string subscription,
        string? vaultType,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.CreatePolicyAsync(request, vaultName, resourceGroup, subscription, tenant, cancellationToken)
            : await dppOps.CreatePolicyAsync(request, vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<OperationResult> UpdatePolicyAsync(
        Policy.PolicyUpdateRequest request,
        string vaultName, string resourceGroup, string subscription,
        string? vaultType,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        if (!VaultTypeResolver.IsRsv(resolved))
        {
            throw new ArgumentException("Update is only supported for RSV (Recovery Services vault) policies. DPP policies do not support update.");
        }

        return await rsvOps.UpdatePolicyAsync(request, vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<List<ProtectableItemInfo>> ListProtectableItemsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? workloadType, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        if (VaultTypeResolver.IsDpp(vaultType))
        {
            throw new ArgumentException("Protectable item discovery is only supported for Recovery Services (RSV) vaults. DPP datasources are protected by their ARM resource ID directly.");
        }

        // Auto-detect vault type when not explicitly specified to avoid routing DPP vaults to RSV
        if (!VaultTypeResolver.IsVaultTypeSpecified(vaultType))
        {
            var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
            if (VaultTypeResolver.IsDpp(resolved))
            {
                throw new ArgumentException(
                    $"Vault '{vaultName}' is a Data Protection (DPP) vault. Protectable item discovery is only supported for Recovery Services (RSV) vaults. " +
                    "DPP datasources (disks, blobs, AKS, etc.) are protected by their ARM resource ID directly using 'azurebackup protecteditem protect'.");
            }
        }

        return await rsvOps.ListProtectableItemsAsync(vaultName, resourceGroup, subscription, workloadType, tenant, cancellationToken);
    }

    public async Task<List<ProtectableContainerInfo>> ListAvailableContainersAsync(
        string vaultName, string resourceGroup, string subscription,
        string? filter, string? storageAccount, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, null, tenant, cancellationToken);
        if (VaultTypeResolver.IsDpp(resolved))
        {
            throw new ArgumentException(
                $"Vault '{vaultName}' is a Data Protection (DPP) vault. Available container discovery is only supported for Recovery Services (RSV) vaults.");
        }

        return await rsvOps.ListAvailableContainersAsync(vaultName, resourceGroup, subscription, filter, storageAccount, tenant, cancellationToken);
    }

    public async Task RefreshContainersAsync(
        string vaultName, string resourceGroup, string subscription,
        string? backupManagementType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, null, tenant, cancellationToken);
        if (VaultTypeResolver.IsDpp(resolved))
        {
            throw new ArgumentException(
                $"Vault '{vaultName}' is a Data Protection (DPP) vault. Container refresh is only supported for Recovery Services (RSV) vaults.");
        }

        await rsvOps.RefreshContainersAsync(vaultName, resourceGroup, subscription, backupManagementType ?? "AzureStorage", tenant, cancellationToken);
    }

    public async Task<ContainerRegisterResult> RegisterContainerAsync(
        string vaultName, string resourceGroup, string subscription,
        string storageAccount, bool acquireLock, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, null, tenant, cancellationToken);
        if (VaultTypeResolver.IsDpp(resolved))
        {
            throw new ArgumentException(
                $"Vault '{vaultName}' is a Data Protection (DPP) vault. Container registration is only supported for Recovery Services (RSV) vaults.");
        }

        var storageAccountId = ResolveStorageAccountId(storageAccount, subscription, resourceGroup);
        return await rsvOps.RegisterContainerAsync(vaultName, resourceGroup, subscription, storageAccountId, acquireLock, tenant, cancellationToken);
    }

    public async Task<InquireResult> InquireContainerAsync(
        string vaultName, string resourceGroup, string subscription,
        string? container, string? storageAccount, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, null, tenant, cancellationToken);
        if (VaultTypeResolver.IsDpp(resolved))
        {
            throw new ArgumentException(
                $"Vault '{vaultName}' is a Data Protection (DPP) vault. Container inquiry is only supported for Recovery Services (RSV) vaults.");
        }

        string containerName;
        if (!string.IsNullOrWhiteSpace(container))
        {
            containerName = container;
        }
        else if (!string.IsNullOrWhiteSpace(storageAccount))
        {
            var storageAccountId = ResolveStorageAccountId(storageAccount, subscription, resourceGroup);
            containerName = DeriveStorageContainerName(storageAccountId, resourceGroup);
        }
        else
        {
            throw new ArgumentException("Specify either --container or --storage-account to identify the container to inquire.");
        }

        return await rsvOps.InquireContainerAsync(vaultName, resourceGroup, subscription, containerName, tenant, cancellationToken);
    }

    private static string ResolveStorageAccountId(string storageAccount, string subscription, string resourceGroup)
    {
        if (storageAccount.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase))
        {
            return storageAccount;
        }

        return $"/subscriptions/{subscription}/resourceGroups/{resourceGroup}/providers/Microsoft.Storage/storageAccounts/{storageAccount}";
    }

    private static string DeriveStorageContainerName(string storageAccountId, string fallbackResourceGroup)
    {
        var id = new ResourceIdentifier(storageAccountId);
        var storageAccountResourceGroup = id.ResourceGroupName ?? fallbackResourceGroup;
        return $"StorageContainer;Storage;{storageAccountResourceGroup};{id.Name}";
    }

    public async Task<Models.BackupStatusResult> GetBackupStatusAsync(
        string datasourceId, string subscription, string location,
        string? tenant, CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        ResourceIdentifier resourceId;
        try
        {
            resourceId = new ResourceIdentifier(datasourceId);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or UriFormatException)
        {
            throw new ArgumentException(
                $"Invalid datasource ID '{datasourceId}'. Expected a fully-qualified ARM resource ID " +
                "(e.g., /subscriptions/{sub}/resourceGroups/{rg}/providers/Microsoft.Compute/virtualMachines/{name}).", ex);
        }

        string? armResourceType = null;
        try
        {
            armResourceType = resourceId.ResourceType.ToString().ToLowerInvariant();
        }
        catch (Exception)
        {
            // ResourceType can throw for malformed IDs
        }

        var datasourceType = string.IsNullOrEmpty(armResourceType)
            ? null
            : MapArmResourceTypeToBackupDataSourceType(armResourceType);

        if (datasourceType != null)
        {
            // RSV-supported resource types use the BackupStatus API
            var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
            var subId = SubscriptionResource.CreateResourceIdentifier(subscription);
            var subResource = armClient.GetSubscriptionResource(subId);

            var content = new BackupStatusContent
            {
                ResourceId = resourceId,
                ResourceType = datasourceType
            };

            Response<SdkBackupStatusResult> response = await subResource.GetBackupStatusAsync(new AzureLocation(location), content, cancellationToken);
            SdkBackupStatusResult status = response.Value;

            return new Models.BackupStatusResult(
                datasourceId,
                status.ProtectionStatus?.ToString(),
                status.VaultId?.ToString(),
                status.PolicyName,
                null,
                null,
                null);
        }

        // DPP-only resource types (disks, blobs, AKS, etc.) - search across DPP vaults
        return await GetDppBackupStatusAsync(datasourceId, subscription, tenant, cancellationToken);
    }

    /// <summary>
    /// For DPP-managed resources (disks, blobs, AKS, etc.), searches across all DPP vaults
    /// to find the backup instance matching the datasource ID.
    /// </summary>
    private async Task<Models.BackupStatusResult> GetDppBackupStatusAsync(
        string datasourceId, string subscription, string? tenant,
        CancellationToken cancellationToken)
    {
        var dppVaults = await dppOps.ListVaultsAsync(subscription, tenant, cancellationToken);

        foreach (var vault in dppVaults.Where(v => v.Name is not null && v.ResourceGroup is not null))
        {
            try
            {
                var items = await dppOps.ListProtectedItemsAsync(vault.Name!, vault.ResourceGroup!, subscription, tenant, cancellationToken);
                var match = items.FirstOrDefault(i =>
                    string.Equals(i.DatasourceId, datasourceId, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return new Models.BackupStatusResult(
                        datasourceId,
                        match.ProtectionStatus ?? "Protected",
                        vault.Id,
                        match.PolicyName,
                        match.LastBackupTime,
                        null,
                        null);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to check backup status in DPP vault '{VaultName}'. Skipping.", vault.Name);
            }
        }

        return new Models.BackupStatusResult(datasourceId, "NotProtected", null, null, null, null, null);
    }

    /// <summary>
    /// Maps ARM resource type strings to the BackupDataSourceType expected by the RSV
    /// Backup Status API. Returns null for DPP-only resource types (disks, blobs, etc.)
    /// that are not supported by the RSV BackupStatus API.
    /// </summary>
    private static BackupDataSourceType? MapArmResourceTypeToBackupDataSourceType(string? armResourceType)
    {
        if (string.IsNullOrEmpty(armResourceType))
        {
            return null;
        }

        // Note: only the default arm is explicitly cast to (BackupDataSourceType?). Without
        // that cast the compiler infers BackupDataSourceType for the switch expression and
        // rewrites `_ => null` as `op_Implicit((string)null)`, which throws
        // ArgumentNullException at runtime for any unmapped (DPP-only) ARM resource type.
        return armResourceType switch
        {
            "microsoft.compute/virtualmachines" => BackupDataSourceType.Vm,
            "microsoft.storage/storageaccounts" => BackupDataSourceType.AzureFileShare,
            "microsoft.sql/servers/databases" => BackupDataSourceType.SqlDatabase,
            _ => (BackupDataSourceType?)null // DPP-only types handled via DPP vault lookup
        };
    }

    public async Task<List<UnprotectedResourceInfo>> FindUnprotectedResourcesAsync(
        string subscription, string? resourceTypeFilter, string? resourceGroup,
        string? tagFilter, string? tenant,
        CancellationToken cancellationToken)
    {
        // BUG-3 fix: validate the caller-supplied resource-type filter before any Azure
        // work so a bad filter (workload alias like "mssql", or malformed value) fails
        // fast with a customer-facing 400 rather than after ARM/vault calls.
        var preParsedTargetTypes = !string.IsNullOrEmpty(resourceTypeFilter)
            ? ValidateAndParseResourceTypeFilter(resourceTypeFilter)
            : null;

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        // Step 1: List all vaults (RSV + DPP) in the subscription (parallelized)
        var rsvVaultsTask = rsvOps.ListVaultsAsync(subscription, tenant, cancellationToken);
        var dppVaultsTask = dppOps.ListVaultsAsync(subscription, tenant, cancellationToken);

        try
        {
            await Task.WhenAll(rsvVaultsTask, dppVaultsTask);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Individual task results are inspected below
        }

        var rsvVaults = rsvVaultsTask.IsCompletedSuccessfully ? rsvVaultsTask.Result : [];
        var dppVaults = dppVaultsTask.IsCompletedSuccessfully ? dppVaultsTask.Result : [];

        if (rsvVaultsTask.IsFaulted)
        {
            logger.LogWarning(rsvVaultsTask.Exception, "Failed to list RSV vaults for unprotected resource scan. DPP vaults will still be checked.");
        }

        if (dppVaultsTask.IsFaulted)
        {
            logger.LogWarning(dppVaultsTask.Exception, "Failed to list DPP vaults for unprotected resource scan. RSV vaults will still be checked.");
        }

        if (rsvVaultsTask.IsFaulted && dppVaultsTask.IsFaulted)
        {
            ExceptionDispatchInfo.Throw(BuildBothVaultListingsFailedException(
                rsvVaultsTask.Exception!,
                dppVaultsTask.Exception!,
                "vault listing during unprotected resource scan"));
        }

        // Step 2: Collect all protected datasource ARM IDs from every vault
        var protectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var rsvTasks = rsvVaults
            .Where(v => v.Name is not null && v.ResourceGroup is not null)
            .Select(async v =>
            {
                try
                {
                    return await rsvOps.ListProtectedItemsAsync(
                        v.Name!, v.ResourceGroup!, subscription, tenant, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to list protected items for RSV vault '{VaultName}' in resource group '{ResourceGroup}'. Skipping vault.", v.Name, v.ResourceGroup);
                    return new List<ProtectedItemInfo>();
                }
            });

        var rsvResults = await Task.WhenAll(rsvTasks);
        foreach (var items in rsvResults)
        {
            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item.DatasourceId))
                {
                    protectedIds.Add(item.DatasourceId);
                }
            }
        }

        var dppTasks = dppVaults
            .Where(v => v.Name is not null && v.ResourceGroup is not null)
            .Select(async v =>
            {
                try
                {
                    return await dppOps.ListProtectedItemsAsync(
                        v.Name!, v.ResourceGroup!, subscription, tenant, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to list protected items for DPP vault '{VaultName}' in resource group '{ResourceGroup}'. Skipping vault.", v.Name, v.ResourceGroup);
                    return new List<ProtectedItemInfo>();
                }
            });

        var dppResults = await Task.WhenAll(dppTasks);
        foreach (var items in dppResults)
        {
            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item.DatasourceId))
                {
                    protectedIds.Add(item.DatasourceId);
                }
            }
        }

        // Step 3: List all resources of protectable types in the subscription
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var subId = SubscriptionResource.CreateResourceIdentifier(subscription);
        var subResource = armClient.GetSubscriptionResource(subId);

        var targetTypes = preParsedTargetTypes ?? s_protectableResourceTypes;

        var unprotected = new List<UnprotectedResourceInfo>();

        foreach (var resourceType in targetTypes)
        {
            var filter = $"resourceType eq '{resourceType}'";

            await foreach (var resource in subResource.GetGenericResourcesAsync(filter: filter, cancellationToken: cancellationToken))
            {
                var resourceId = resource.Id?.ToString();
                if (string.IsNullOrEmpty(resourceId))
                {
                    continue;
                }

                // Apply optional resource group filter
                if (!string.IsNullOrEmpty(resourceGroup) &&
                    !string.Equals(resource.Id?.ResourceGroupName, resourceGroup, StringComparisons.ResourceGroup))
                {
                    continue;
                }

                // Apply optional tag filter (format: "key=value")
                if (!string.IsNullOrEmpty(tagFilter) && tagFilter.Contains('=', StringComparison.Ordinal))
                {
                    var parts = tagFilter.Split('=', 2);
                    var tagKey = parts[0];
                    var tagValue = parts.Length > 1 ? parts[1] : string.Empty;

                    if (resource.Data.Tags is null ||
                        !resource.Data.Tags.TryGetValue(tagKey, out var actualValue) ||
                        !string.Equals(actualValue, tagValue, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                // Skip if already protected
                if (protectedIds.Contains(resourceId))
                {
                    continue;
                }

                unprotected.Add(new UnprotectedResourceInfo(
                    resourceId,
                    resource.Data.Name,
                    resource.Data.ResourceType.ToString(),
                    resource.Id?.ResourceGroupName,
                    resource.Data.Location.ToString(),
                    resource.Data.Tags?.ToDictionary(t => t.Key, t => t.Value),
                    DiscoverySource: "arm"));
            }
        }

        // Step 4: Enrich with RSV protectable items (sub-resources like SQL DBs, file shares)
        // Skip vault enrichment when the caller specified a resource-type filter because
        // vault-discovered item types (e.g. "AzureFileShare") don't match ARM resource
        // types (e.g. "Microsoft.Storage/storageAccounts").
        if (!string.IsNullOrEmpty(resourceTypeFilter))
        {
            return unprotected;
        }

        // Limit concurrent vault queries to avoid ARM throttling (429) in subscriptions with many vaults
        const int maxConcurrency = 5;
        var throttle = new SemaphoreSlim(maxConcurrency);

        var enrichmentTasks = rsvVaults
            .Where(v => v.Name is not null && v.ResourceGroup is not null)
            .Where(v => string.IsNullOrEmpty(resourceGroup) ||
                string.Equals(v.ResourceGroup, resourceGroup, StringComparisons.ResourceGroup))
            .Select(async v =>
            {
                await throttle.WaitAsync(cancellationToken);
                try
                {
                    return (Vault: v, Items: await rsvOps.ListDiscoveredProtectableItemsAsync(
                        v.Name!, v.ResourceGroup!, subscription, tenant, cancellationToken));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to list protectable items for RSV vault '{VaultName}' in resource group '{ResourceGroup}'. Skipping vault enrichment.", v.Name, v.ResourceGroup);
                    return (Vault: v, Items: new List<ProtectableItemInfo>());
                }
                finally
                {
                    throttle.Release();
                }
            });

        var enrichmentResults = await Task.WhenAll(enrichmentTasks);
        var seenVaultItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (vault, items) in enrichmentResults)
        {
            foreach (var item in items)
            {
                // Skip items that are already protected or in protecting state
                if (string.Equals(item.ProtectionState, "Protected", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(item.ProtectionState, "Protecting", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Skip if this item's ID is already in the protected set
                if (!string.IsNullOrEmpty(item.Id) && protectedIds.Contains(item.Id))
                {
                    continue;
                }

                // Skip duplicate vault-discovered items (same item registered in multiple vaults)
                if (!string.IsNullOrEmpty(item.Id) && !seenVaultItemIds.Add(item.Id))
                {
                    continue;
                }

                unprotected.Add(new UnprotectedResourceInfo(
                    item.Id,
                    item.FriendlyName ?? item.Name,
                    item.ProtectableItemType,
                    vault.ResourceGroup,
                    null,
                    null,
                    ParentResourceId: item.ServerName ?? item.ParentName,
                    DiscoverySource: "vault",
                    VaultName: vault.Name,
                    ProtectionState: item.ProtectionState));
            }
        }

        return unprotected;
    }

    public async Task<OperationResult> ConfigureImmutabilityAsync(
        string vaultName, string resourceGroup, string subscription,
        AzureBackupImmutabilityState immutabilityState,
        AzureBackupImmutabilityType immutabilityType,
        int? immutabilityDurationDays,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);

        // 'Enabled' is a backward-compatible alias for 'Unlocked'; both RSV and DPP APIs
        // require the canonical 'Unlocked' value on the wire.
        var normalizedState = immutabilityState == AzureBackupImmutabilityState.Enabled
            ? AzureBackupImmutabilityState.Unlocked
            : immutabilityState;

        // TimeBased requires a duration; AsPerPolicy ignores it. Validate here (single source of truth).
        if (normalizedState != AzureBackupImmutabilityState.Disabled
            && immutabilityType == AzureBackupImmutabilityType.TimeBased
            && (immutabilityDurationDays is null || immutabilityDurationDays < 30 || immutabilityDurationDays > 36135))
        {
            throw new ArgumentException(
                "'--immutability-duration-days' is required when '--immutability-type' is 'TimeBased' and must be between 30 and 36135.",
                nameof(immutabilityDurationDays));
        }

        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.ConfigureImmutabilityAsync(vaultName, resourceGroup, subscription, normalizedState, immutabilityType, immutabilityDurationDays, tenant, cancellationToken)
            : await dppOps.ConfigureImmutabilityAsync(vaultName, resourceGroup, subscription, normalizedState, immutabilityType, immutabilityDurationDays, tenant, cancellationToken);
    }

    public async Task<OperationResult> ConfigureSoftDeleteAsync(
        string vaultName, string resourceGroup, string subscription,
        AzureBackupSoftDeleteState softDeleteState,
        int softDeleteRetentionDays,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        if (softDeleteRetentionDays < 14 || softDeleteRetentionDays > 180)
        {
            throw new ArgumentException(
                "'--soft-delete-retention-days' must be between 14 and 180.",
                nameof(softDeleteRetentionDays));
        }

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.ConfigureSoftDeleteAsync(vaultName, resourceGroup, subscription, softDeleteState, softDeleteRetentionDays, tenant, cancellationToken)
            : await dppOps.ConfigureSoftDeleteAsync(vaultName, resourceGroup, subscription, softDeleteState, softDeleteRetentionDays, tenant, cancellationToken);
    }

    public async Task<OperationResult> ConfigureCrossRegionRestoreAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        if (VaultTypeResolver.IsRsv(resolved))
        {
            return await rsvOps.ConfigureCrossRegionRestoreAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
        }
        return await dppOps.ConfigureCrossRegionRestoreAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<OperationResult> ConfigureMultiUserAuthorizationAsync(
        string vaultName, string resourceGroup, string subscription,
        string resourceGuardId, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.ConfigureMultiUserAuthorizationAsync(vaultName, resourceGroup, subscription, resourceGuardId, tenant, cancellationToken)
            : await dppOps.ConfigureMultiUserAuthorizationAsync(vaultName, resourceGroup, subscription, resourceGuardId, tenant, cancellationToken);
    }

    public async Task<OperationResult> DisableMultiUserAuthorizationAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.DisableMultiUserAuthorizationAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken)
            : await dppOps.DisableMultiUserAuthorizationAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<OperationResult> ConfigureEncryptionAsync(
        string vaultName, string resourceGroup, string subscription,
        string keyVaultUri, string keyName, string identityType,
        string? keyVersion, string? userAssignedIdentityId,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        var resolved = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
        return VaultTypeResolver.IsRsv(resolved)
            ? await rsvOps.ConfigureEncryptionAsync(vaultName, resourceGroup, subscription, keyVaultUri, keyName, identityType, keyVersion, userAssignedIdentityId, tenant, cancellationToken)
            : await dppOps.ConfigureEncryptionAsync(vaultName, resourceGroup, subscription, keyVaultUri, keyName, identityType, keyVersion, userAssignedIdentityId, tenant, cancellationToken);
    }

    // ---------------------------------------------------------------------
    // Resource Guard (Microsoft.DataProtection/resourceGuards) operations.
    // Resource Guards are subscription/RG-scoped, not vault-scoped. They are
    // referenced by vaults (RSV or DPP) via Multi-User Authorization (MUA).
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> s_mandatoryResourceGuardOps = new(StringComparer.OrdinalIgnoreCase)
    {
        "disableSoftDelete",
        "disableMultiUserAuthorization",
        "removeMUAProtection",
        "disableSecurityFeatures"
    };

    private static ResourceGuardInfo ToResourceGuardInfo(ResourceGuardData data)
    {
        var id = data.Id;
        var name = data.Name;
        var location = data.Location.ToString();
        // ARM ID: /subscriptions/{sub}/resourceGroups/{rg}/providers/Microsoft.DataProtection/resourceGuards/{name}
        var resourceGroup = id?.ResourceGroupName ?? string.Empty;

        var exclusions = data.Properties?.VaultCriticalOperationExclusionList is { } excl
            ? excl.ToList()
            : new List<string>();

        var protectedOps = data.Properties?.ResourceGuardOperations is { } ops
            ? ops.Select(o => o.VaultCriticalOperation ?? string.Empty).Where(s => !string.IsNullOrEmpty(s)).ToList()
            : new List<string>();

        var tags = data.Tags is { Count: > 0 }
            ? data.Tags.ToDictionary(kv => kv.Key, kv => kv.Value)
            : null;

        return new ResourceGuardInfo(
            id?.ToString() ?? string.Empty,
            name,
            location,
            resourceGroup,
            exclusions,
            protectedOps,
            tags,
            data.Properties?.ProvisioningState?.ToString(),
            data.Properties?.Description);
    }

    public async Task<ResourceGuardInfo> CreateResourceGuardAsync(
        string resourceGuardName, string resourceGroup, string subscription, string location,
        IReadOnlyList<string>? excludedOperations, IReadOnlyDictionary<string, string>? tags,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(resourceGuardName), resourceGuardName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(location), location));

        if (excludedOperations is not null)
        {
            var conflicts = excludedOperations
                .Where(o => s_mandatoryResourceGuardOps.Contains(o))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (conflicts.Count > 0)
            {
                throw new ArgumentException(
                    $"The following operations cannot be excluded from a Resource Guard because they are mandatory: {string.Join(", ", conflicts)}. " +
                    $"Remove them from --excluded-operations. Typical valid RSV exclusion values are: deleteProtection, getSecurityPIN, updatePolicy, updateProtection.");
            }
        }

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var collection = rgResource.GetResourceGuards();

        var data = new ResourceGuardData(new AzureLocation(location))
        {
            Properties = new ResourceGuardProperties()
        };
        if (excludedOperations is not null)
        {
            foreach (var op in excludedOperations)
            {
                data.Properties.VaultCriticalOperationExclusionList.Add(op);
            }
        }
        if (tags is not null)
        {
            foreach (var kv in tags)
            {
                data.Tags[kv.Key] = kv.Value;
            }
        }

        var operation = await collection.CreateOrUpdateAsync(WaitUntil.Started, resourceGuardName, data, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);
        return ToResourceGuardInfo(operation.Value.Data);
    }

    public async Task<ResourceGuardInfo> GetResourceGuardAsync(
        string resourceGuardName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(resourceGuardName), resourceGuardName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var id = ResourceGuardResource.CreateResourceIdentifier(subscription, resourceGroup, resourceGuardName);
        var resource = armClient.GetResourceGuardResource(id);
        var response = await resource.GetAsync(cancellationToken);
        return ToResourceGuardInfo(response.Value.Data);
    }

    public async Task<List<ResourceGuardInfo>> ListResourceGuardsAsync(
        string subscription, string? resourceGroup, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var results = new List<ResourceGuardInfo>();
        if (!string.IsNullOrEmpty(resourceGroup))
        {
            var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
            var rgResource = armClient.GetResourceGroupResource(rgId);
            var collection = rgResource.GetResourceGuards();
            await foreach (var item in collection.GetAllAsync(cancellationToken))
            {
                results.Add(ToResourceGuardInfo(item.Data));
            }
        }
        else
        {
            var subId = SubscriptionResource.CreateResourceIdentifier(subscription);
            var subResource = armClient.GetSubscriptionResource(subId);
            await foreach (var item in subResource.GetResourceGuardsAsync(cancellationToken))
            {
                results.Add(ToResourceGuardInfo(item.Data));
            }
        }
        return results;
    }

    public async Task<OperationResult> DeleteResourceGuardAsync(
        string resourceGuardName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(resourceGuardName), resourceGuardName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var id = ResourceGuardResource.CreateResourceIdentifier(subscription, resourceGroup, resourceGuardName);
        var resource = armClient.GetResourceGuardResource(id);
        var operation = await resource.DeleteAsync(WaitUntil.Started, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);
        return new OperationResult("Succeeded", null, $"Resource Guard '{resourceGuardName}' deleted from resource group '{resourceGroup}'.");
    }

    // Private endpoint operations. RSV-only in the v2 experience described in
    // azurebackup-rsv-mcp-improvements-plan.md §PR 4. For DPP (Backup vaults) we surface a
    // clear NotSupportedException instead of silently routing to a non-existent code path.

    public async Task<PrivateEndpointConnectionInfo> CreatePrivateEndpointAsync(
        string vaultName, string resourceGroup, string subscription,
        string privateEndpointName, string vnetSubnetId, string groupId,
        string? location, bool autoApprove,
        string? privateDnsZoneIds, string? privateDnsZoneGroupName,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        EnsurePrivateEndpointVaultType(await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken));
        return await rsvOps.CreatePrivateEndpointAsync(
            vaultName, resourceGroup, subscription, privateEndpointName, vnetSubnetId,
            string.IsNullOrWhiteSpace(groupId) ? "AzureBackup" : groupId,
            location, autoApprove, privateDnsZoneIds, privateDnsZoneGroupName, tenant, cancellationToken);
    }

    public async Task<PrivateEndpointConnectionInfo> GetPrivateEndpointAsync(
        string vaultName, string resourceGroup, string subscription,
        string privateEndpointConnectionName, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        EnsurePrivateEndpointVaultType(await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken));
        return await rsvOps.GetPrivateEndpointAsync(
            vaultName, resourceGroup, subscription, privateEndpointConnectionName,
            tenant, cancellationToken);
    }

    public async Task<List<PrivateEndpointConnectionInfo>> ListPrivateEndpointsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        EnsurePrivateEndpointVaultType(await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken));
        return await rsvOps.ListPrivateEndpointsAsync(
            vaultName, resourceGroup, subscription, tenant, cancellationToken);
    }

    public async Task<OperationResult> DeletePrivateEndpointAsync(
        string vaultName, string resourceGroup, string subscription,
        string privateEndpointConnectionName, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        EnsurePrivateEndpointVaultType(await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken));
        return await rsvOps.DeletePrivateEndpointAsync(
            vaultName, resourceGroup, subscription, privateEndpointConnectionName,
            tenant, cancellationToken);
    }

    public async Task<PrivateEndpointConnectionInfo> SetPrivateEndpointConnectionStateAsync(
        string vaultName, string resourceGroup, string subscription,
        string privateEndpointConnectionName, PrivateEndpointConnectionAction action,
        string? description, string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        subscription = await ResolveSubscriptionIdAsync(subscription, tenant, cancellationToken);
        EnsurePrivateEndpointVaultType(await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken));
        var targetStatus = action == PrivateEndpointConnectionAction.Approve
            ? PrivateEndpointConnectionStatus.Approved
            : PrivateEndpointConnectionStatus.Rejected;
        return await rsvOps.SetPrivateEndpointConnectionStateAsync(
            vaultName, resourceGroup, subscription, privateEndpointConnectionName,
            targetStatus, description, tenant, cancellationToken);
    }

    private static void EnsurePrivateEndpointVaultType(string resolvedVaultType)
    {
        if (!VaultTypeResolver.IsRsv(resolvedVaultType))
        {
            throw new NotSupportedException(
                "Private Endpoints are not supported for Backup vaults (DPP). Only Recovery Services vaults (RSV) expose Private Endpoint Connections. Use --vault-type rsv, or run this command against an RSV.");
        }
    }


    private async Task<string> ResolveVaultTypeAsync(
        string vaultName, string resourceGroup, string subscription,
        string? vaultType, string? tenant,
        CancellationToken cancellationToken)
    {
        if (VaultTypeResolver.IsVaultTypeSpecified(vaultType))
        {
            return vaultType!;
        }

        RequestFailedException? rsvAccessFailure = null;
        try
        {
            await rsvOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
            return VaultTypeResolver.Rsv;
        }
        catch (RequestFailedException ex) when (ex.Status is 401 or 403)
        {
            logger.LogDebug(ex, "RSV probe for vault '{VaultName}' returned {Status}. Trying DPP.", vaultName, ex.Status);
            rsvAccessFailure = ex;
        }
        catch (RequestFailedException ex) when (ex.Status is 404)
        {
            logger.LogDebug(ex, "RSV probe for vault '{VaultName}' returned 404. Trying DPP.", vaultName);
        }

        try
        {
            await dppOps.GetVaultAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
            return VaultTypeResolver.Dpp;
        }
        catch (RequestFailedException ex) when (ex.Status is 401 or 403 or 404)
        {
            throw VaultAccessFailure(vaultName, rsvAccessFailure, ex)
                ?? new KeyNotFoundException($"Vault '{vaultName}' not found in resource group '{resourceGroup}'. Verify the vault name and resource group, or specify --vault-type to skip auto-detection.");
        }
    }

    /// <summary>
    /// Picks the failure to report when neither the RSV nor the DPP probe for a vault succeeded. Returns null when
    /// both returned 404, the only case where the vault is known not to exist. Otherwise the 401 or 403 (401 wins
    /// over 403) is kept as the inner <see cref="RequestFailedException"/>, so the command reports that status
    /// instead of a 500, or a 404 for a vault that may exist but could not be read.
    /// </summary>
    private static Exception? VaultAccessFailure(
        string vaultName, RequestFailedException? rsvAccessFailure, RequestFailedException dppFailure)
    {
        var accessFailure = (rsvAccessFailure, dppFailure.Status) switch
        {
            (null, 404) => null,
            (null, _) => dppFailure,
            (_, 404) => rsvAccessFailure,
            ({ Status: 401 }, _) => rsvAccessFailure,
            _ => dppFailure,
        };

        if (accessFailure is null)
        {
            return null;
        }

        var message = dppFailure.Status == 404
            ? $"Authorization failed for vault '{vaultName}' as an RSV vault, and it was not found as a DPP vault, so it could not be determined whether the vault exists. Verify your RBAC permissions on the vault, or specify --vault-type to skip auto-detection. Details: {accessFailure.Message}"
            : $"Authorization failed for vault '{vaultName}'. Verify your RBAC permissions on the vault, or specify --vault-type to skip auto-detection. Details: {accessFailure.Message}";
        return new UnauthorizedAccessException(message, accessFailure);
    }

    private static async Task<T> AutoDetectAndExecuteAsync<T>(
        Func<Task<T>> rsvAction, Func<Task<T>> dppAction, string vaultName)
    {
        RequestFailedException? rsvAccessFailure = null;

        try
        {
            return await rsvAction();
        }
        catch (RequestFailedException ex) when (ex.Status is 401 or 403)
        {
            // RSV auth failure  -  try DPP before giving up
            rsvAccessFailure = ex;
        }
        catch (RequestFailedException ex) when (ex.Status is 404)
        {
            // RSV not found  -  try DPP
        }

        try
        {
            return await dppAction();
        }
        catch (RequestFailedException ex) when (ex.Status is 401 or 403 or 404)
        {
            throw VaultAccessFailure(vaultName, rsvAccessFailure, ex)
                ?? new KeyNotFoundException($"Vault '{vaultName}' not found as either RSV or DPP vault. Verify the vault name and resource group, or specify --vault-type to skip auto-detection.");
        }
    }

    /// <summary>
    /// Workload/service aliases that customers frequently supply to --resource-type-filter
    /// but which are NOT ARM resource types. Detected explicitly so we can surface a
    /// clearer error steering the caller toward vault-level protectable-item discovery.
    /// </summary>
    private static readonly HashSet<string> s_workloadAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        "mssql", "sql", "sqldatabase", "sqldb", "azuresql",
        "saphana", "hana",
        "sapase", "ase",
        "azurefiles", "afs", "fileshare", "fileshares"
    };

    /// <summary>
    /// Validates that each resource type in the filter matches the expected ARM resource type format
    /// (e.g., "Microsoft.Compute/virtualMachines") to prevent OData injection.
    ///
    /// BUG-3 fix: throws <see cref="RequestFailedException"/> (HTTP 400) instead of
    /// <see cref="ArgumentException"/> so the telemetry classifier does not bucket
    /// customer input errors as MCP-side bugs. Also detects common workload aliases
    /// (mssql, saphana, sapase, azurefiles, ...) which are NOT ARM resource types and
    /// steers the caller toward the vault-discovery path.
    /// </summary>
    private static string[] ValidateAndParseResourceTypeFilter(string resourceTypeFilter)
    {
        var types = resourceTypeFilter.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var type in types)
        {
            if (s_workloadAliases.Contains(type))
            {
                throw new RequestFailedException(
                    status: 400,
                    message:
                        $"'{type}' is a workload/service alias, not an ARM resource type. " +
                        "The --resource-type-filter option only accepts ARM resource types " +
                        "(e.g. 'Microsoft.Compute/virtualMachines'). To discover unprotected " +
                        "SQL databases in VMs, SAP HANA, SAP ASE, or Azure File Shares, omit " +
                        "--resource-type-filter so the vault-discovery pass runs; those workloads " +
                        "are then listed with 'discoverySource: vault' in the results.",
                    errorCode: "InvalidWorkloadAliasInResourceTypeFilter",
                    innerException: null);
            }

            if (!ArmResourceTypeRegex().IsMatch(type))
            {
                throw new RequestFailedException(
                    status: 400,
                    message:
                        $"Invalid resource type format '{type}'. Expected format: " +
                        "'Microsoft.Provider/resourceType' (e.g., 'Microsoft.Compute/virtualMachines').",
                    errorCode: "InvalidResourceTypeFilter",
                    innerException: null);
            }
        }

        return types;
    }

    [GeneratedRegex(@"^[A-Za-z0-9]+\.[A-Za-z0-9]+(/[A-Za-z0-9]+)+$")]
    private static partial Regex ArmResourceTypeRegex();
}
