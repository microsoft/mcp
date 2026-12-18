// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.RecoveryServices;
using Azure.ResourceManager.RecoveryServices.Models;
using Azure.ResourceManager.RecoveryServicesBackup;
using Azure.ResourceManager.RecoveryServicesBackup.Models;
using Azure.ResourceManager.Resources;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.AzureBackup.Services;

public sealed partial class RsvBackupOperations(IAzureService azureService) : BaseAzureService(azureService), IRsvBackupOperations
{
    private const string VaultType = VaultTypeResolver.Rsv;
    private const string FabricName = "Azure";
    private const string ProtectedItemsApiVersion = "2025-02-01";

    public async Task<VaultCreateResult> CreateVaultAsync(
        string vaultName, string resourceGroup, string subscription, string location,
        string? sku, string? storageType, string? tenant,
        bool enablePublicNetworkAccess = false, CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(location), location));

        // Validate before any ARM call so an invalid value never leaves a half-configured vault behind.
        var requestedRedundancy = ParseStorageRedundancy(storageType, nameof(storageType));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var collection = rgResource.GetRecoveryServicesVaults();

        // This MCP tool is create-only, although the underlying ARM operation is an upsert.
        // Do not treat authorization or transport failures as proof that the vault is absent.
        if ((await collection.ExistsAsync(vaultName, cancellationToken)).Value)
        {
            throw new RequestFailedException(409,
                "The vault already exists. Use 'azurebackup_vault_update' ('azurebackup vault update') to modify it, or choose a different name for a new vault.");
        }

        var vaultSku = new RecoveryServicesSku(RecoveryServicesSkuName.Standard);
        var vaultData = new RecoveryServicesVaultData(new AzureLocation(location))
        {
            Sku = vaultSku,
            Properties = new RecoveryServicesVaultProperties
            {
                PublicNetworkAccess = enablePublicNetworkAccess ? VaultPublicNetworkAccess.Enabled : VaultPublicNetworkAccess.Disabled,
                // Storage redundancy is a vault property; the legacy backupstorageconfig API is rejected
                // with BMSUserErrorRedundancySettingsUseVaultApi. The service requires both redundancy
                // settings together, and a new vault starts with Cross-Region Restore disabled.
                RedundancySettings = requestedRedundancy is { } redundancy
                    ? new VaultPropertiesRedundancySettings
                    {
                        StandardTierStorageRedundancy = redundancy,
                        CrossRegionRestore = CrossRegionRestore.Disabled
                    }
                    : null
            }
        };

        var result = await collection.CreateOrUpdateAsync(WaitUntil.Started, vaultName, vaultData, cancellationToken);
        await WaitForLroCompletionAsync(result, cancellationToken);

        var storageRedundancy = result.Value.Data.Properties?.RedundancySettings?.StandardTierStorageRedundancy?.ToString();
        if (requestedRedundancy is { } requested)
        {
            // Read back the vault and, if the create did not apply the requested value, set it with a vault PATCH.
            try
            {
                storageRedundancy = await ApplyStorageRedundancyAsync(armClient, vaultName, resourceGroup, subscription, requested, CrossRegionRestore.Disabled, cancellationToken);
            }
            catch (Exception ex) when (ex is RequestFailedException or InvalidOperationException)
            {
                var tenantArgument = string.IsNullOrEmpty(tenant) ? string.Empty : $" --tenant \"{tenant}\"";
                var message =
                    $"Vault '{vaultName}' was created, but setting storage redundancy to '{requested}' failed. " +
                    $"The vault may still use the default GeoRedundant storage. Before configuring backup, retry with " +
                    $"'azurebackup vault update --subscription \"{subscription}\"{tenantArgument} --resource-group \"{resourceGroup}\" " +
                    $"--vault \"{vaultName}\" --vault-type rsv --redundancy {requested}'. " +
                    $"Details: {ex.Message}";
                if (ex is RequestFailedException requestFailed)
                {
                    throw new RequestFailedException(requestFailed.Status, message, requestFailed.ErrorCode, requestFailed);
                }
                throw new InvalidOperationException(message, ex);
            }
        }

        return new VaultCreateResult(
            result.Value.Id?.ToString(),
            result.Value.Data.Name,
            VaultType,
            result.Value.Data.Location.Name,
            result.Value.Data.Properties?.ProvisioningState,
            result.Value.Data.Properties?.PublicNetworkAccess?.ToString(),
            storageRedundancy);
    }

    private static StandardTierStorageRedundancy? ParseStorageRedundancy(string? value, string parameterName) =>
        value?.ToLowerInvariant() switch
        {
            null or "" => (StandardTierStorageRedundancy?)null,
            "georedundant" => StandardTierStorageRedundancy.GeoRedundant,
            "locallyredundant" => StandardTierStorageRedundancy.LocallyRedundant,
            "zoneredundant" => StandardTierStorageRedundancy.ZoneRedundant,
            _ => throw new ArgumentException(
                $"Invalid storage redundancy: '{value}'. Valid values: GeoRedundant, LocallyRedundant, ZoneRedundant.",
                parameterName)
        };

    public async Task<BackupVaultInfo> GetVaultAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken,
        VaultExpand expand = VaultExpand.None)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        var mua = (expand & VaultExpand.Mua) != 0
            ? await GetMuaProxyAsync(armClient, subscription, resourceGroup, vaultName, cancellationToken)
            : default;
        var storageConfigCrossRegionRestore = (expand & VaultExpand.Security) != 0
            ? await TryGetStorageConfigCrossRegionRestoreAsync(armClient, subscription, resourceGroup, vaultName, cancellationToken)
            : null;

        return MapToVaultInfo(vault.Value.Data, resourceGroup, expand, mua.state, mua.resourceGuardId, storageConfigCrossRegionRestore);
    }

    public async Task<List<BackupVaultInfo>> ListVaultsAsync(
        string subscription, string? tenant,
        CancellationToken cancellationToken,
        VaultExpand expand = VaultExpand.None)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var subId = SubscriptionResource.CreateResourceIdentifier(subscription);
        var subResource = armClient.GetSubscriptionResource(subId);

        var vaults = new List<BackupVaultInfo>();
        await foreach (var vault in subResource.GetRecoveryServicesVaultsAsync(cancellationToken))
        {
            var rg = vault.Id?.ResourceGroupName;
            var mua = (expand & VaultExpand.Mua) != 0 && rg is not null
                ? await GetMuaProxyAsync(armClient, subscription, rg, vault.Data.Name, cancellationToken)
                : default;
            var storageConfigCrossRegionRestore = (expand & VaultExpand.Security) != 0 && rg is not null
                ? await TryGetStorageConfigCrossRegionRestoreAsync(armClient, subscription, rg, vault.Data.Name, cancellationToken)
                : null;
            vaults.Add(MapToVaultInfo(vault.Data, rg, expand, mua.state, mua.resourceGuardId, storageConfigCrossRegionRestore));
        }

        return vaults;
    }

    private static async Task<(string? state, string? resourceGuardId)> GetMuaProxyAsync(
        ArmClient armClient, string subscription, string resourceGroup, string vaultName,
        CancellationToken cancellationToken)
    {
        try
        {
            var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
            var rgResource = armClient.GetResourceGroupResource(rgId);
            var proxyResponse = await rgResource.GetResourceGuardProxyAsync(vaultName, "VaultProxy", cancellationToken);
            var proxyId = proxyResponse.Value.Data.Properties?.ResourceGuardResourceId?.ToString();
            return ("Enabled", proxyId);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return ("Disabled", null);
        }
    }

    public async Task<ProtectResult> ProtectItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string datasourceId, string policyName, string? containerName,
        string? datasourceType, DiskExclusionSpec? diskExclusion, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(datasourceId), datasourceId),
            (nameof(policyName), policyName));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken: cancellationToken);
        var vaultLocation = vault.Value.Data.Location;

        var policyArmId = BackupProtectionPolicyResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, policyName);

        var profile = RsvDatasourceRegistry.ResolveOrDefault(datasourceType);

        // Selective disk backup is only meaningful for IaaS VM protected items.
        var hasDiskExclusion = diskExclusion is not null && diskExclusion.HasAnyValue;
        if (hasDiskExclusion && profile.ProtectedItemType != RsvProtectedItemType.IaasVm)
        {
            throw new ArgumentException(
                "Selective disk backup (--disk-list-setting, --disks-list, --exclude-all-data-disks) is only supported for RSV IaaS VM protected items. " +
                $"The specified datasource resolved to '{profile.FriendlyName}'. " +
                "See https://learn.microsoft.com/azure/backup/selective-disk-backup-restore for details.");
        }

        if (profile.IsWorkloadType)
        {
            if (string.IsNullOrEmpty(containerName))
            {
                throw new ArgumentException($"The --container parameter is required for {profile.FriendlyName} workload protection. Use 'azurebackup protectableitem list' to discover containers and items.");
            }

            if (datasourceId.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"For {profile.FriendlyName} workload protection, --datasource-id must be the protectable item name " +
                    $"(e.g., 'SAPHanaDatabase;instance;dbname'), not an ARM resource ID. " +
                    $"Use 'azurebackup protectableitem list' to discover protectable item names.");
            }

            var protectedItemName = datasourceId; // For workloads, datasourceId is the protectable item name
            var protectedItemId = BackupProtectedItemResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, containerName, protectedItemName);

            BackupGenericProtectedItem protectedItemProperties = profile.ProtectedItemType switch
            {
                RsvProtectedItemType.SapHanaDatabase => new VmWorkloadSapHanaDatabaseProtectedItem { PolicyId = policyArmId },
                _ => new VmWorkloadSqlDatabaseProtectedItem { PolicyId = policyArmId }, // SQL, ASE use the same type
            };

            var protectedItemData = new BackupProtectedItemData(vaultLocation) { Properties = protectedItemProperties };
            var protectedItemResource = armClient.GetBackupProtectedItemResource(protectedItemId);
            var result = await protectedItemResource.UpdateAsync(WaitUntil.Started, protectedItemData, cancellationToken);

            var jobId = await FindLatestJobIdAsync(armClient, subscription, resourceGroup, vaultName, "ConfigureBackup", cancellationToken);
            var operationId = ExtractOperationIdFromResponse(result.GetRawResponse());

            return await BuildRsvProtectResultAsync(
                armClient, subscription, resourceGroup, vaultName, protectedItemName, jobId, operationId,
                "Workload protection", cancellationToken);
        }

        if (profile.ProtectedItemType == RsvProtectedItemType.AzureFileShare)
        {
            var fsContainer = containerName ?? RsvNamingHelper.DeriveContainerName(datasourceId, datasourceType);
            var fsProtectedItemName = RsvNamingHelper.DeriveProtectedItemName(datasourceId, datasourceType);

            var containerId = BackupProtectionContainerResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, fsContainer);
            var containerResource = armClient.GetBackupProtectionContainerResource(containerId);
            try
            {
                await containerResource.InquireAsync(filter: null, cancellationToken);
                // The container inquiry API is asynchronous on the server side. A brief delay
                // allows the service to register the container before we attempt to configure
                // protection on the file share. Without this, protection requests may fail with 404.
                await Task.Delay(5000, cancellationToken);
            }
            catch (RequestFailedException ex) when (ex.Status is 404 or 409)
            {
                // Inquiry may fail if container isn't registered yet (404) or is already being processed (409) - expected during protection setup
            }

            var fsProtectedItemId = BackupProtectedItemResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, fsContainer, fsProtectedItemName);

            var parsedDatasourceId = new ResourceIdentifier(datasourceId);
            var storageAccountId = RsvNamingHelper.GetStorageAccountId(parsedDatasourceId);

            var fsProtectedItemData = new BackupProtectedItemData(vaultLocation)
            {
                Properties = new FileshareProtectedItem
                {
                    PolicyId = policyArmId,
                    SourceResourceId = new ResourceIdentifier(storageAccountId)
                }
            };

            var fsProtectedItemResource = armClient.GetBackupProtectedItemResource(fsProtectedItemId);
            var fsResult = await fsProtectedItemResource.UpdateAsync(WaitUntil.Started, fsProtectedItemData, cancellationToken);

            var fsJobId = await FindLatestJobIdAsync(armClient, subscription, resourceGroup, vaultName, "ConfigureBackup", cancellationToken);
            var fsOperationId = ExtractOperationIdFromResponse(fsResult.GetRawResponse());

            return await BuildRsvProtectResultAsync(
                armClient, subscription, resourceGroup, vaultName, fsProtectedItemName, fsJobId, fsOperationId,
                "File share protection", cancellationToken);
        }

        // For IaaS VM protection MCP follows the same approach as `az backup protection enable-for-vm`:
        // submit the protected-item PUT directly. The Recovery Services backend registers the
        // VM container as part of accepting the protect request, so a separate refresh +
        // discovery poll is unnecessary and was causing 180s timeouts on freshly created VMs.
        var container = containerName ?? RsvNamingHelper.DeriveContainerName(datasourceId);
        var vmProtectedItemName = RsvNamingHelper.DeriveProtectedItemName(datasourceId);

        var vmProtectedItemId = BackupProtectedItemResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, FabricName, container, vmProtectedItemName);

        var vmProtectedItem = new IaasComputeVmProtectedItem
        {
            PolicyId = policyArmId,
            SourceResourceId = new ResourceIdentifier(datasourceId)
        };

        ApplyDiskExclusionToProtectedItem(vmProtectedItem, diskExclusion);

        var vmProtectedItemData = new BackupProtectedItemData(vaultLocation)
        {
            Properties = vmProtectedItem
        };

        var vmProtectedItemResource = armClient.GetBackupProtectedItemResource(vmProtectedItemId);
        var vmResult = await vmProtectedItemResource.UpdateAsync(WaitUntil.Started, vmProtectedItemData, cancellationToken);

        var vmJobId = await FindLatestJobIdAsync(armClient, subscription, resourceGroup, vaultName, "ConfigureBackup", cancellationToken);
        var vmOperationId = ExtractOperationIdFromResponse(vmResult.GetRawResponse());

        return await BuildRsvProtectResultAsync(
            armClient, subscription, resourceGroup, vaultName, vmProtectedItemName, vmJobId, vmOperationId,
            "VM protection", cancellationToken);
    }

    public async Task<ProtectedItemInfo> GetProtectedItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? containerName, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(protectedItemName), protectedItemName));

        if (RsvProtectedItemMatcher.RequiresResolution(protectedItemName, containerName))
        {
            // UX-1: friendly names (or no container) are resolved from the list, using --container as a hint.
            var items = await ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
            return RsvProtectedItemMatcher.Resolve(items, protectedItemName, containerName, vaultName);
        }

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var itemId = BackupProtectedItemResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, FabricName, containerName!, protectedItemName);
        var itemResource = armClient.GetBackupProtectedItemResource(itemId);
        try
        {
            var item = await itemResource.GetAsync(cancellationToken: cancellationToken);
            return MapToProtectedItemInfo(item.Value.Data);
        }
        catch (RequestFailedException ex) when (RsvProtectedItemMatcher.IsItemLookupFailure(ex))
        {
            // UX-1: qualified-looking names that the service still rejects get one list-based resolution.
            var items = await ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
            var candidates = RsvProtectedItemMatcher.FindCandidates(items, protectedItemName, containerName);
            if (candidates.Count != 1)
            {
                throw;
            }

            return candidates[0];
        }
    }

    public async Task<List<ProtectedItemInfo>> ListProtectedItemsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        // NEW-8: the SDK pageable deserializes a whole page at once, so one malformed item (for
        // example a classic VM with an empty resource ID) failed the entire listing. Page manually
        // with the same request as the SDK and deserialize each item independently.
        var pipeline = await CreateArmPipelineAsync(tenant, cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);

        var items = new List<ProtectedItemInfo>();
        string? nextLink = null;
        var visitedLinks = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            using var request = pipeline.CreateRequest();
            request.Method = RequestMethod.Get;
            if (nextLink is null)
            {
                request.Uri.Reset(AzureService.CloudConfiguration.ArmEnvironment.Endpoint);
                foreach (var segment in vaultId.ToString().Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    request.Uri.AppendPath("/", escape: false);
                    request.Uri.AppendPath(segment, escape: true);
                }
                request.Uri.AppendPath("/backupProtectedItems", escape: false);
                request.Uri.AppendQuery("api-version", ProtectedItemsApiVersion, true);
            }
            else
            {
                if (!Uri.TryCreate(nextLink, UriKind.Absolute, out var nextUri) || nextUri.Scheme != Uri.UriSchemeHttps)
                {
                    throw new InvalidDataException("The protected item listing returned an invalid next page link.");
                }

                // The service controls nextLink. Authorize it against the configured cloud's ARM endpoint
                // before sending, independently of the pipeline's ARM URI validation policy.
                AzureService.ValidateAzureServiceEndpoint(nextUri.AbsoluteUri, "arm");
                request.Uri.Reset(nextUri);
            }
            request.Headers.Add("Accept", "application/json");

            using var response = await pipeline.SendRequestAsync(request, cancellationToken);
            if (response.Status != (int)HttpStatusCode.OK)
            {
                throw new RequestFailedException(response);
            }

            if (response.ContentStream is null)
            {
                break;
            }

            using var document = await System.Text.Json.JsonDocument.ParseAsync(response.ContentStream, cancellationToken: cancellationToken);
            var page = RsvProtectedItemPageReader.ReadPage(document.RootElement, MapToProtectedItemInfo);
            items.AddRange(page.Items);

            nextLink = page.NextLink;
            if (nextLink is not null && !visitedLinks.Add(nextLink))
            {
                throw new InvalidDataException("The protected item listing returned a repeated next page link.");
            }
        }
        while (nextLink is not null);

        return items;
    }

    /// <summary>
    /// Creates an authenticated ARM pipeline configured like the shared <see cref="ArmClient"/>:
    /// cloud-aware transport (recording-aware), ARM endpoint validation on every send, default
    /// policies, and Azure SDK retry defaults.
    /// </summary>
    private async Task<HttpPipeline> CreateArmPipelineAsync(string? tenant, CancellationToken cancellationToken)
    {
        var credential = await GetCredential(tenant, cancellationToken);
        var options = new ArmClientOptions();
        AzureService.ConfigureArmClientOptions(options);
        AddDefaultPolicies(options);
        if (EnvironmentHelpers.IsPlaybackTesting())
        {
            // Match AzureHelper.CreateArmClientAsync so playback never times out into a retry.
            options.Retry.NetworkTimeout = TimeSpan.FromMinutes(10);
        }

        return HttpPipelineBuilder.Build(
            options,
            new BearerTokenAuthenticationPolicy(credential, AzureService.CloudConfiguration.ArmEnvironment.DefaultScope));
    }

    public async Task<BackupPolicyInfo> GetPolicyAsync(
        string vaultName, string resourceGroup, string subscription,
        string policyName, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(policyName), policyName));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var policyId = BackupProtectionPolicyResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, policyName);
        var policyResource = armClient.GetBackupProtectionPolicyResource(policyId);
        var policy = await policyResource.GetAsync(cancellationToken);

        return MapToPolicyInfo(policy.Value.Data);
    }

    public async Task<List<BackupPolicyInfo>> ListPoliciesAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        var policies = new List<BackupPolicyInfo>();
        await foreach (var policy in rgResource.GetBackupProtectionPolicies(vaultName).GetAllAsync(cancellationToken: cancellationToken))
        {
            policies.Add(MapToPolicyInfo(policy.Data));
        }

        return policies;
    }

    public async Task<BackupJobInfo> GetJobAsync(
        string vaultName, string resourceGroup, string subscription,
        string jobId, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(jobId), jobId));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var jobResourceId = BackupJobResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, jobId);
        var jobResource = armClient.GetBackupJobResource(jobResourceId);
        var job = await jobResource.GetAsync(cancellationToken);

        return MapToJobInfo(job.Value.Data, includeDiagnostics: true);
    }

    public async Task<List<BackupJobInfo>> ListJobsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        var jobs = new List<BackupJobInfo>();
        await foreach (var job in rgResource.GetBackupJobs(vaultName).GetAllAsync(cancellationToken: cancellationToken))
        {
            jobs.Add(MapToJobInfo(job.Data));
        }

        return jobs;
    }

    public async Task<RecoveryPointInfo> GetRecoveryPointAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string recoveryPointId, string? containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(protectedItemName), protectedItemName),
            (nameof(recoveryPointId), recoveryPointId));

        var target = RsvProtectedItemMatcher.RequiresResolution(protectedItemName, containerName)
            ? await ResolveProtectedItemTargetAsync(vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken)
            : (Container: containerName!, Item: protectedItemName, Resolved: false);

        try
        {
            return await GetRecoveryPointCoreAsync(target.Container, target.Item);
        }
        catch (RequestFailedException ex) when (!target.Resolved && RsvProtectedItemMatcher.IsItemLookupFailure(ex))
        {
            var retry = await TryResolveProtectedItemTargetAsync(
                vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken);
            if (retry is null || IsSameTarget(retry.Value, target.Container, target.Item))
            {
                throw;
            }

            return await GetRecoveryPointCoreAsync(retry.Value.Container, retry.Value.Item);
        }

        async Task<RecoveryPointInfo> GetRecoveryPointCoreAsync(string container, string item)
        {
            var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
            var rpId = BackupRecoveryPointResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, container, item, recoveryPointId);
            var rpResource = armClient.GetBackupRecoveryPointResource(rpId);
            var rp = await rpResource.GetAsync(cancellationToken);
            return MapToRecoveryPointInfo(rp.Value.Data);
        }
    }

    public async Task<List<RecoveryPointInfo>> ListRecoveryPointsAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(protectedItemName), protectedItemName));

        var target = RsvProtectedItemMatcher.RequiresResolution(protectedItemName, containerName)
            ? await ResolveProtectedItemTargetAsync(vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken)
            : (Container: containerName!, Item: protectedItemName, Resolved: false);

        try
        {
            return await ListRecoveryPointsCoreAsync(target.Container, target.Item);
        }
        catch (RequestFailedException ex) when (!target.Resolved && RsvProtectedItemMatcher.IsItemLookupFailure(ex))
        {
            var retry = await TryResolveProtectedItemTargetAsync(
                vaultName, resourceGroup, subscription, protectedItemName, containerName, tenant, cancellationToken);
            if (retry is null || IsSameTarget(retry.Value, target.Container, target.Item))
            {
                throw;
            }

            return await ListRecoveryPointsCoreAsync(retry.Value.Container, retry.Value.Item);
        }

        async Task<List<RecoveryPointInfo>> ListRecoveryPointsCoreAsync(string container, string item)
        {
            var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
            var itemId = BackupProtectedItemResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, container, item);
            var itemResource = armClient.GetBackupProtectedItemResource(itemId);
            var collection = itemResource.GetBackupRecoveryPoints();

            // The SDK may fail to deserialize one malformed recovery point. Keep the valid remainder.
            return await EnumerateTolerantAsync(
                collection.GetAllAsync(cancellationToken: cancellationToken),
                static recoveryPoint => MapToRecoveryPointInfo(recoveryPoint.Data),
                cancellationToken);
        }
    }

    /// <summary>
    /// Enumerates an async sequence while tolerating a bounded number of consecutive SDK format failures.
    /// </summary>
    internal static async Task<List<TResult>> EnumerateTolerantAsync<TSource, TResult>(
        IAsyncEnumerable<TSource> source,
        Func<TSource, TResult> selector,
        CancellationToken cancellationToken,
        int maxConsecutiveFailures = 3)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);

        var results = new List<TResult>();
        var enumerator = source.GetAsyncEnumerator(cancellationToken);
        var consecutiveFailures = 0;
        try
        {
            while (true)
            {
                try
                {
                    if (!await enumerator.MoveNextAsync())
                    {
                        break;
                    }

                    results.Add(selector(enumerator.Current));
                    consecutiveFailures = 0;
                }
                catch (FormatException)
                {
                    if (++consecutiveFailures >= maxConsecutiveFailures)
                    {
                        break;
                    }
                }
            }
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        return results;
    }

    /// <summary>
    /// Resolves the container and internal item name for an RSV protected item from the protected item list (UX-1).
    /// Friendly names such as a VM name are accepted, and <paramref name="containerHint"/> narrows the match.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No listed item matches.</exception>
    /// <exception cref="CommandValidationException">More than one listed item matches.</exception>
    private async Task<(string Container, string Item, bool Resolved)> ResolveProtectedItemTargetAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? containerHint, string? tenant,
        CancellationToken cancellationToken)
    {
        var items = await ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
        var match = RsvProtectedItemMatcher.Resolve(items, protectedItemName, containerHint, vaultName);
        return (RsvProtectedItemMatcher.GetContainerName(match)!, match.Name, true);
    }

    /// <summary>
    /// Like <see cref="ResolveProtectedItemTargetAsync"/>, but returns null instead of throwing when there is no unique match.
    /// </summary>
    private async Task<(string Container, string Item, bool Resolved)?> TryResolveProtectedItemTargetAsync(
        string vaultName, string resourceGroup, string subscription,
        string protectedItemName, string? containerHint, string? tenant,
        CancellationToken cancellationToken)
    {
        var items = await ListProtectedItemsAsync(vaultName, resourceGroup, subscription, tenant, cancellationToken);
        var candidates = RsvProtectedItemMatcher.FindCandidates(items, protectedItemName, containerHint);
        if (candidates.Count != 1 || RsvProtectedItemMatcher.GetContainerName(candidates[0]) is not { } container)
        {
            return null;
        }

        return (container, candidates[0].Name, true);
    }

    private static bool IsSameTarget((string Container, string Item, bool Resolved) target, string container, string item) =>
        string.Equals(target.Container, container, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(target.Item, item, StringComparison.OrdinalIgnoreCase);


    public async Task<OperationResult> UpdateVaultAsync(
        string vaultName, string resourceGroup, string subscription,
        string? redundancy, string? softDelete, string? softDeleteRetentionDays,
        string? immutabilityState, string? identityType, string? userAssignedIdentity,
        string? publicNetworkAccess, string? tags,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));
        var requestedRedundancy = ParseStorageRedundancy(redundancy, nameof(redundancy));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        // Resolve Cross-Region Restore and reject an incompatible redundancy before any write,
        // so a rejected request leaves identity, network access, and tags unchanged.
        CrossRegionRestore? crossRegionRestore = null;
        if (requestedRedundancy is { } requestedBeforePatch
            && vault.Value.Data.Properties?.RedundancySettings?.StandardTierStorageRedundancy != requestedBeforePatch)
        {
            crossRegionRestore = await ResolveCrossRegionRestoreAsync(armClient, vault.Value.Data, vaultName, resourceGroup, subscription, cancellationToken);
            EnsureRedundancyAllowed(vaultName, requestedBeforePatch, crossRegionRestore);
        }

        var patchData = new RecoveryServicesVaultPatch(vault.Value.Data.Location);

        if (!string.IsNullOrEmpty(identityType))
        {
            patchData.Identity = VaultIdentityHelper.BuildManagedServiceIdentity(identityType, userAssignedIdentity);
        }
        else if (!string.IsNullOrEmpty(userAssignedIdentity))
        {
            throw new ArgumentException(
                "--user-assigned-identity was provided but --identity-type is not set. Set --identity-type to 'UserAssigned' or 'SystemAssigned,UserAssigned' to associate user-assigned identities.");
        }

        if (!string.IsNullOrEmpty(publicNetworkAccess))
        {
            patchData.Properties ??= new RecoveryServicesVaultProperties();
            patchData.Properties.PublicNetworkAccess = ParsePublicNetworkAccess(publicNetworkAccess);
        }

        if (!string.IsNullOrEmpty(tags))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(tags);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    patchData.Tags[prop.Name] = prop.Value.GetString() ?? string.Empty;
                }
            }
            catch (System.Text.Json.JsonException ex)
            {
                throw new ArgumentException($"Invalid JSON format for --tags. Expected a JSON object like '{{\"key\":\"value\"}}'. Details: {ex.Message}", ex);
            }
        }

        var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        // RSV storage redundancy is set through the vault API and verified by read-back.
        if (requestedRedundancy is { } requested)
        {
            await ApplyStorageRedundancyAsync(armClient, vaultName, resourceGroup, subscription, requested, crossRegionRestore, cancellationToken);
        }

        // Delegate soft delete and immutability to their dedicated methods for RSV vaults,
        // since RSV vault patch only supports identity and tag updates.
        if (!string.IsNullOrEmpty(softDelete))
        {
            if (!Enum.TryParse<AzureBackupSoftDeleteState>(softDelete, ignoreCase: true, out var softDeleteEnum))
            {
                throw new ArgumentException(
                    $"Invalid soft delete state '{softDelete}'. Valid values: Off, On, AlwaysOn.",
                    nameof(softDelete));
            }
            if (!int.TryParse(softDeleteRetentionDays, out var retentionDays) || retentionDays < 14 || retentionDays > 180)
            {
                throw new ArgumentException(
                    "Soft delete retention days is required (14-180) when updating soft delete state via 'vault update'.",
                    nameof(softDeleteRetentionDays));
            }
            await ConfigureSoftDeleteAsync(vaultName, resourceGroup, subscription, softDeleteEnum, retentionDays, tenant, cancellationToken);
        }

        if (!string.IsNullOrEmpty(immutabilityState))
        {
            if (!Enum.TryParse<AzureBackupImmutabilityState>(immutabilityState, ignoreCase: true, out var immutabilityEnum))
            {
                throw new ArgumentException(
                    $"Invalid immutability state '{immutabilityState}'. Valid values: Disabled, Unlocked, Enabled, Locked.",
                    nameof(immutabilityState));
            }
            var normalizedImmutability = immutabilityEnum == AzureBackupImmutabilityState.Enabled
                ? AzureBackupImmutabilityState.Unlocked
                : immutabilityEnum;
            // 'vault update' does not currently plumb immutability-type / duration; default to
            // AsPerPolicy which is safe for both Disabled and Unlocked. Users needing TimeBased
            // should use 'governance immutability' instead.
            await ConfigureImmutabilityAsync(vaultName, resourceGroup, subscription, normalizedImmutability, AzureBackupImmutabilityType.AsPerPolicy, immutabilityDurationDays: null, tenant, cancellationToken);
        }

        return new OperationResult("Succeeded", null, $"Vault '{vaultName}' updated successfully.");
    }

    /// <summary>
    /// Sets the Recovery Services vault storage redundancy through the vault API
    /// (<c>properties.redundancySettings.standardTierStorageRedundancy</c>) and verifies the stored value by
    /// read-back. The legacy BackupResourceStorageConfig API is rejected for this setting with
    /// <c>BMSUserErrorRedundancySettingsUseVaultApi</c>. Returns the verified redundancy.
    /// </summary>
    /// <param name="knownCrossRegionRestore">
    /// Cross-Region Restore state to send when the vault GET does not report one; Azure rejects
    /// <c>redundancySettings</c> without it. Callers resolve it with <see cref="ResolveCrossRegionRestoreAsync"/>
    /// or pass the known state of a new vault.
    /// </param>
    private static async Task<string> ApplyStorageRedundancyAsync(
        ArmClient armClient, string vaultName, string resourceGroup,
        string subscription, StandardTierStorageRedundancy requested,
        CrossRegionRestore? knownCrossRegionRestore, CancellationToken cancellationToken)
    {
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var current = (await vaultResource.GetAsync(cancellationToken)).Value.Data;
        var currentSettings = current.Properties?.RedundancySettings;
        if (currentSettings?.StandardTierStorageRedundancy == requested)
        {
            return requested.ToString();
        }

        // CRR cannot be disabled once enabled; never send a stale 'Disabled' from the vault GET over a resolved 'Enabled'.
        var crossRegionRestore = knownCrossRegionRestore == CrossRegionRestore.Enabled
            ? CrossRegionRestore.Enabled
            : currentSettings?.CrossRegionRestore ?? knownCrossRegionRestore;
        EnsureRedundancyAllowed(vaultName, requested, crossRegionRestore);

        // Send the existing Cross-Region Restore state so the PATCH changes only storage redundancy.
        var patchData = new RecoveryServicesVaultPatch(current.Location)
        {
            Properties = new RecoveryServicesVaultProperties
            {
                RedundancySettings = new VaultPropertiesRedundancySettings
                {
                    StandardTierStorageRedundancy = requested,
                    CrossRegionRestore = crossRegionRestore
                }
            }
        };

        var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        var applied = (await vaultResource.GetAsync(cancellationToken)).Value.Data.Properties?.RedundancySettings?.StandardTierStorageRedundancy;
        if (applied != requested)
        {
            throw new InvalidOperationException(
                $"Azure accepted the storage redundancy change for vault '{vaultName}', but the vault reports '{applied?.ToString() ?? "unknown"}' instead of '{requested}'. " +
                "Storage redundancy can change only before any item is protected in the vault. Verify with 'azurebackup vault get'.");
        }

        return requested.ToString();
    }

    /// <summary>
    /// Returns the vault's Cross-Region Restore state. The vault GET can omit it or report a stale 'Disabled'
    /// (for example after 'disasterrecovery enable-crr' wrote the backup storage configuration), so unless the
    /// vault reports 'Enabled', the backup configuration GET (<c>crossRegionRestoreFlag</c>) is also read.
    /// CRR cannot be disabled once enabled, so either source reporting it enabled wins. Only that read is
    /// used; redundancy is never written there.
    /// </summary>
    private static async Task<CrossRegionRestore> ResolveCrossRegionRestoreAsync(
        ArmClient armClient, RecoveryServicesVaultData vault, string vaultName, string resourceGroup,
        string subscription, CancellationToken cancellationToken)
    {
        var reported = vault.Properties?.RedundancySettings?.CrossRegionRestore;
        if (reported == CrossRegionRestore.Enabled)
        {
            return CrossRegionRestore.Enabled;
        }

        bool? storageConfigEnabled;
        try
        {
            storageConfigEnabled = await GetStorageConfigCrossRegionRestoreAsync(armClient, subscription, resourceGroup, vaultName, cancellationToken);
        }
        catch (RequestFailedException) when (reported is not null)
        {
            // The vault reported a state; keep it when the backup configuration cannot be read.
            return reported.Value;
        }

        return storageConfigEnabled == true
            ? CrossRegionRestore.Enabled
            : reported ?? CrossRegionRestore.Disabled;
    }

    private static async Task<bool?> GetStorageConfigCrossRegionRestoreAsync(
        ArmClient armClient, string subscription, string resourceGroup, string vaultName,
        CancellationToken cancellationToken)
    {
        var configId = BackupResourceConfigResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var config = await armClient.GetBackupResourceConfigResource(configId).GetAsync(cancellationToken);
        return config.Value.Data.Properties?.EnableCrossRegionRestore;
    }

    /// <summary>
    /// Reads <c>crossRegionRestoreFlag</c> from the backup storage configuration for 'vault get'. Returns null
    /// when it cannot be read (for example, missing permissions) so the vault resource state is reported alone.
    /// </summary>
    private static async Task<bool?> TryGetStorageConfigCrossRegionRestoreAsync(
        ArmClient armClient, string subscription, string resourceGroup, string vaultName,
        CancellationToken cancellationToken)
    {
        try
        {
            return await GetStorageConfigCrossRegionRestoreAsync(armClient, subscription, resourceGroup, vaultName, cancellationToken);
        }
        catch (RequestFailedException)
        {
            return null;
        }
    }

    private static void EnsureRedundancyAllowed(string vaultName, StandardTierStorageRedundancy requested, CrossRegionRestore? crossRegionRestore)
    {
        if (crossRegionRestore == CrossRegionRestore.Enabled && requested != StandardTierStorageRedundancy.GeoRedundant)
        {
            throw new ArgumentException(
                $"Vault '{vaultName}' has Cross-Region Restore enabled, which requires GeoRedundant storage, so it cannot switch to {requested}. " +
                "Keep --redundancy GeoRedundant, or use a vault without Cross-Region Restore.");
        }
    }

    public async Task<OperationResult> CreatePolicyAsync(
        Policy.PolicyCreateRequest request,
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var policyName = request.Policy;
        var workloadType = request.WorkloadType;

        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(policyName), policyName),
            (nameof(workloadType), workloadType));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultResourceId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultResourceId);
        var vault = await vaultResource.GetAsync(cancellationToken);
        var vaultLocation = vault.Value.Data.Location;

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var policyCollection = rgResource.GetBackupProtectionPolicies(vaultName);

        var policyProperties = Policy.RsvPolicyBuilder.Build(request);

        var policyData = new BackupProtectionPolicyData(vaultLocation)
        {
            Properties = policyProperties
        };

        // --policy-tags maps to ARM resource tags on the policy (RSV only).
        ApplyPolicyTags(policyData.Tags, request.PolicyTags);

        var operation = await policyCollection.CreateOrUpdateAsync(WaitUntil.Started, policyName, policyData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null, $"Policy '{policyName}' created in vault '{vaultName}'.");
    }

    private static void ApplyPolicyTags(IDictionary<string, string> destination, string? tagsCsv)
    {
        if (string.IsNullOrWhiteSpace(tagsCsv))
        {
            return;
        }

        foreach (var pair in tagsCsv!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx <= 0 || idx == pair.Length - 1)
            {
                continue;
            }

            var key = pair[..idx].Trim();
            var value = pair[(idx + 1)..].Trim();
            if (key.Length > 0)
            {
                destination[key] = value;
            }
        }
    }

    public async Task<OperationResult> UpdatePolicyAsync(
        Policy.PolicyUpdateRequest request,
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var validation = Policy.PolicyUpdateValidator.Validate(request);
        if (!validation.IsValid)
        {
            throw new ArgumentException(string.Join(" ", validation.Issues.Select(i => $"[{i.Flag}] {i.Message}")));
        }

        var policyName = request.Policy;
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(policyName), policyName));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var policyCollection = rgResource.GetBackupProtectionPolicies(vaultName);
        var existingPolicy = await policyCollection.GetAsync(policyName, cancellationToken);
        var policyData = existingPolicy.Value.Data;
        var policyProperties = policyData.Properties as BackupGenericProtectionPolicy
            ?? throw new ArgumentException($"Policy '{policyName}' has an unsupported properties type.", nameof(policyName));

        Policy.IaasVmPolicyUpdater.ValidateWorkload(policyProperties, request);
        if (!request.HasAnyInput())
        {
            return new OperationResult("Succeeded", null, $"No changes specified for policy '{policyName}'. Policy remains unchanged.");
        }

        if (policyProperties is IaasVmProtectionPolicy vmPolicy)
        {
            MergeIaasVmExtended(vmPolicy, request);
            Policy.IaasVmPolicyUpdater.MergeTags(policyData.Tags, request.PolicyTags);
        }
        else
        {
            DateTimeOffset? newScheduleTime = request.ScheduleTime is null
                ? null : Policy.PolicyUpdateValidator.ParseTime(request.ScheduleTime);
            int? newRetentionDays = request.DailyRetentionDays is null
                ? null : Policy.PolicyUpdateValidator.ParsePositive(request.DailyRetentionDays);
            UpdatePolicyScheduleAndRetention(policyProperties, newScheduleTime, newRetentionDays);
        }

        try
        {
            // Reuse the fetched resource and properties, including Resource Guard and unknown SDK fields.
            var operation = await policyCollection.CreateOrUpdateAsync(WaitUntil.Started, policyName, policyData, cancellationToken);
            await WaitForLroCompletionAsync(operation, cancellationToken);
        }
        catch (NullReferenceException)
        {
            throw CreatePolicyMaterializationError(policyName!, vaultName);
        }
        return new OperationResult("Succeeded", null, $"Policy '{policyName}' updated in vault '{vaultName}'.");
    }

    /// <summary>
    /// Builds the error surfaced when the Azure SDK cannot materialize the updated policy response.
    /// The update may have applied, so callers are directed to verify the current policy state.
    /// </summary>
    internal static RequestFailedException CreatePolicyMaterializationError(string policyName, string vaultName) =>
        new(
            (int)HttpStatusCode.InternalServerError,
            $"The update for policy '{policyName}' in vault '{vaultName}' was submitted, but the Azure SDK could not " +
            "deserialize the updated policy from the service response (a known SDK limitation for some IaaS VM policy shapes). " +
            "The change may have been applied - verify the current policy with 'azurebackup policy get'.");

    /// <summary>
    /// Applies all VM updates through the subtype-preserving updater, including legacy flags.
    /// </summary>
    internal static void MergeIaasVmExtended(IaasVmProtectionPolicy vmPolicy, Policy.PolicyUpdateRequest req)
        => Policy.IaasVmPolicyUpdater.Apply(vmPolicy, req);

    /// <summary>
    /// Merges explicitly supplied LTR tiers without replacing existing SDK instances or omitted times.
    /// </summary>
    internal static void MergeIaasVmRetention(LongTermRetentionPolicy retention, Policy.PolicyUpdateRequest req,
        IList<DateTimeOffset> scheduleTimes, bool scheduleChanged = false)
    {
        if (req.WeeklyRetentionWeeks > 0)
        {
            bool replaceTimes = scheduleChanged || retention.WeeklySchedule is null;
            var weekly = retention.WeeklySchedule ?? new WeeklyRetentionSchedule();
            weekly.RetentionDuration ??= new RetentionDuration();
            weekly.RetentionDuration.Count = req.WeeklyRetentionWeeks;
            weekly.RetentionDuration.DurationType = RetentionDurationType.Weeks;
            weekly.DaysOfTheWeek.Clear();
            foreach (var day in Policy.RsvPolicyBuilder.ParseDaysOfWeek(req.WeeklyRetentionDaysOfWeek))
            {
                weekly.DaysOfTheWeek.Add(day);
            }
            if (replaceTimes)
            {
                weekly.RetentionTimes.Clear();
                foreach (var time in scheduleTimes)
                { weekly.RetentionTimes.Add(time); }
            }
            retention.WeeklySchedule = weekly;
        }

        if (req.MonthlyRetentionMonths > 0)
        {
            bool replaceTimes = scheduleChanged || retention.MonthlySchedule is null;
            var monthly = retention.MonthlySchedule ?? new MonthlyRetentionSchedule();
            monthly.RetentionDuration ??= new RetentionDuration();
            monthly.RetentionDuration.Count = req.MonthlyRetentionMonths;
            monthly.RetentionDuration.DurationType = RetentionDurationType.Months;
            monthly.RetentionScheduleDailyDaysOfTheMonth.Clear();
            if (req.MonthlyRetentionDaysOfMonth is not null)
            {
                monthly.RetentionScheduleFormatType = RetentionScheduleFormat.Daily;
                monthly.RetentionScheduleWeekly = null;
                foreach (var day in Policy.RsvPolicyBuilder.ParseDaysOfMonth(req.MonthlyRetentionDaysOfMonth))
                {
                    monthly.RetentionScheduleDailyDaysOfTheMonth.Add(day);
                }
            }
            else
            {
                monthly.RetentionScheduleFormatType = RetentionScheduleFormat.Weekly;
                monthly.RetentionScheduleWeekly ??= new WeeklyRetentionFormat();
                monthly.RetentionScheduleWeekly.DaysOfTheWeek.Clear();
                monthly.RetentionScheduleWeekly.WeeksOfTheMonth.Clear();
                foreach (var day in Policy.RsvPolicyBuilder.ParseDaysOfWeek(req.MonthlyRetentionDaysOfWeek))
                {
                    monthly.RetentionScheduleWeekly.DaysOfTheWeek.Add(day);
                }
                foreach (var week in Policy.RsvPolicyBuilder.ParseWeeksOfMonth(req.MonthlyRetentionWeekOfMonth))
                {
                    monthly.RetentionScheduleWeekly.WeeksOfTheMonth.Add(week);
                }
            }
            if (replaceTimes)
            {
                monthly.RetentionTimes.Clear();
                foreach (var time in scheduleTimes)
                { monthly.RetentionTimes.Add(time); }
            }
            retention.MonthlySchedule = monthly;
        }

        if (req.YearlyRetentionYears > 0)
        {
            bool replaceTimes = scheduleChanged || retention.YearlySchedule is null;
            var yearly = retention.YearlySchedule ?? new YearlyRetentionSchedule();
            yearly.RetentionDuration ??= new RetentionDuration();
            yearly.RetentionDuration.Count = req.YearlyRetentionYears;
            yearly.RetentionDuration.DurationType = RetentionDurationType.Years;
            yearly.MonthsOfYear.Clear();
            foreach (var month in Policy.RsvPolicyBuilder.ParseMonthsOfYear(req.YearlyRetentionMonths))
            {
                yearly.MonthsOfYear.Add(month);
            }
            yearly.RetentionScheduleDailyDaysOfTheMonth.Clear();
            if (req.YearlyRetentionDaysOfMonth is not null)
            {
                yearly.RetentionScheduleFormatType = RetentionScheduleFormat.Daily;
                yearly.RetentionScheduleWeekly = null;
                foreach (var day in Policy.RsvPolicyBuilder.ParseDaysOfMonth(req.YearlyRetentionDaysOfMonth))
                {
                    yearly.RetentionScheduleDailyDaysOfTheMonth.Add(day);
                }
            }
            else
            {
                yearly.RetentionScheduleFormatType = RetentionScheduleFormat.Weekly;
                yearly.RetentionScheduleWeekly ??= new WeeklyRetentionFormat();
                yearly.RetentionScheduleWeekly.DaysOfTheWeek.Clear();
                yearly.RetentionScheduleWeekly.WeeksOfTheMonth.Clear();
                foreach (var day in Policy.RsvPolicyBuilder.ParseDaysOfWeek(req.YearlyRetentionDaysOfWeek))
                {
                    yearly.RetentionScheduleWeekly.DaysOfTheWeek.Add(day);
                }
                foreach (var week in Policy.RsvPolicyBuilder.ParseWeeksOfMonth(req.YearlyRetentionWeekOfMonth))
                {
                    yearly.RetentionScheduleWeekly.WeeksOfTheMonth.Add(week);
                }
            }
            if (replaceTimes)
            {
                yearly.RetentionTimes.Clear();
                foreach (var time in scheduleTimes)
                { yearly.RetentionTimes.Add(time); }
            }
            retention.YearlySchedule = yearly;
        }
    }
    private static void UpdatePolicyScheduleAndRetention(BackupGenericProtectionPolicy policyProperties, DateTimeOffset? newScheduleTime, int? newRetentionDays)
    {
        bool scheduleApplied = newScheduleTime is null;
        bool retentionApplied = newRetentionDays is null;

        switch (policyProperties)
        {
            case VmWorkloadProtectionPolicy wlPolicy:
                foreach (var subPolicy in wlPolicy.SubProtectionPolicy)
                {
                    if (subPolicy.PolicyType?.ToString() == "Full")
                    {
                        if (newScheduleTime is not null && subPolicy.SchedulePolicy is SimpleSchedulePolicy fullSchedule)
                        {
                            var scheduleRunTime = NormalizeScheduleTime(newScheduleTime.Value);
                            fullSchedule.ScheduleRunTimes.Clear();
                            fullSchedule.ScheduleRunTimes.Add(scheduleRunTime);
                            scheduleApplied = true;
                        }

                        if (newRetentionDays is not null && subPolicy.RetentionPolicy is LongTermRetentionPolicy fullRetention && fullRetention.DailySchedule is not null)
                        {
                            fullRetention.DailySchedule.RetentionDuration = new RetentionDuration { Count = newRetentionDays.Value, DurationType = RetentionDurationType.Days };
                            if (newScheduleTime is not null)
                            {
                                var scheduleRunTime = NormalizeScheduleTime(newScheduleTime.Value);
                                fullRetention.DailySchedule.RetentionTimes.Clear();
                                fullRetention.DailySchedule.RetentionTimes.Add(scheduleRunTime);
                            }
                            retentionApplied = true;
                        }
                    }
                }
                break;

            case FileShareProtectionPolicy fsPolicy:
                if (newScheduleTime is not null && fsPolicy.SchedulePolicy is SimpleSchedulePolicy fsSchedule)
                {
                    var scheduleRunTime = NormalizeScheduleTime(newScheduleTime.Value);
                    fsSchedule.ScheduleRunTimes.Clear();
                    fsSchedule.ScheduleRunTimes.Add(scheduleRunTime);
                    scheduleApplied = true;
                }

                if (fsPolicy.RetentionPolicy is LongTermRetentionPolicy fsRetention && fsRetention.DailySchedule is not null)
                {
                    if (newRetentionDays is not null)
                    {
                        fsRetention.DailySchedule.RetentionDuration = new RetentionDuration { Count = newRetentionDays.Value, DurationType = RetentionDurationType.Days };
                        retentionApplied = true;
                    }

                    if (newScheduleTime is not null)
                    {
                        var scheduleRunTime = NormalizeScheduleTime(newScheduleTime.Value);
                        fsRetention.DailySchedule.RetentionTimes.Clear();
                        fsRetention.DailySchedule.RetentionTimes.Add(scheduleRunTime);
                    }
                }
                else if (newRetentionDays is not null)
                {
                    // Retention policy type not supported for update
                }
                break;

            default:
                throw new ArgumentException($"Unsupported policy type '{policyProperties.GetType().Name}'. Only IaasVM, VmWorkload (SQL/HANA), and FileShare policies are supported for update.");
        }

        if (!scheduleApplied)
        {
            throw new ArgumentException(
                $"Schedule update could not be applied. Policy uses '{policyProperties.GetType().Name}' with a schedule type that is not supported for update. Only SimpleSchedulePolicy is supported.");
        }

        if (!retentionApplied)
        {
            throw new ArgumentException(
                $"Retention update could not be applied. Policy uses '{policyProperties.GetType().Name}' with a retention type that is not supported for update. Only LongTermRetentionPolicy with a daily schedule is supported.");
        }
    }

    private static DateTimeOffset NormalizeScheduleTime(DateTimeOffset input) =>
        new(input.Year, input.Month, input.Day, input.Hour, input.Minute, 0, TimeSpan.Zero);

    public async Task<OperationResult> ConfigureImmutabilityAsync(
        string vaultName, string resourceGroup, string subscription,
        AzureBackupImmutabilityState immutabilityState,
        AzureBackupImmutabilityType immutabilityType,
        int? immutabilityDurationDays,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        var patchData = new RecoveryServicesVaultPatch(vault.Value.Data.Location)
        {
            Properties = new RecoveryServicesVaultProperties
            {
                SecuritySettings = BuildImmutabilitySettings(immutabilityState, immutabilityType, immutabilityDurationDays),
            }
        };
        var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null, $"Immutability set to '{immutabilityState}' for vault '{vaultName}'.");
    }

    /// <summary>
    /// Builds the RSV vault security-settings payload for an immutability update.
    /// Extracted for regression testing: api-version 2026-05-01+ requires
    /// <c>ImmutabilitySettings.Configuration.Type</c> whenever the state is not <c>Disabled</c>.
    /// </summary>
    internal static RecoveryServicesSecuritySettings BuildImmutabilitySettings(
        AzureBackupImmutabilityState immutabilityState,
        AzureBackupImmutabilityType immutabilityType,
        int? immutabilityDurationDays)
    {
        var immutabilitySettings = new ImmutabilitySettings
        {
            State = immutabilityState.ToString() switch
            {
                nameof(AzureBackupImmutabilityState.Disabled) => Azure.ResourceManager.RecoveryServices.Models.ImmutabilityState.Disabled,
                nameof(AzureBackupImmutabilityState.Unlocked) => Azure.ResourceManager.RecoveryServices.Models.ImmutabilityState.Unlocked,
                nameof(AzureBackupImmutabilityState.Locked) => Azure.ResourceManager.RecoveryServices.Models.ImmutabilityState.Locked,
                // 'Enabled' should have been normalized to 'Unlocked' upstream; guard here just in case.
                nameof(AzureBackupImmutabilityState.Enabled) => Azure.ResourceManager.RecoveryServices.Models.ImmutabilityState.Unlocked,
                _ => throw new ArgumentOutOfRangeException(nameof(immutabilityState), immutabilityState, "Unsupported immutability state."),
            },
        };

        // api-version 2026-05-01+ requires ImmutabilityConfiguration whenever state != Disabled.
        // For Disabled, omit Configuration so we don't send a nonsensical Type/Duration pair.
        if (immutabilityState != AzureBackupImmutabilityState.Disabled)
        {
            immutabilitySettings.Configuration = new ImmutabilityConfiguration
            {
                Type = immutabilityType switch
                {
                    AzureBackupImmutabilityType.AsPerPolicy => ImmutabilityType.AsPerPolicy,
                    AzureBackupImmutabilityType.TimeBased => ImmutabilityType.TimeBased,
                    _ => throw new ArgumentOutOfRangeException(nameof(immutabilityType), immutabilityType, "Unsupported immutability type."),
                },
                DurationInDays = immutabilityType == AzureBackupImmutabilityType.TimeBased ? immutabilityDurationDays : null,
            };
        }

        return new RecoveryServicesSecuritySettings
        {
            ImmutabilitySettings = immutabilitySettings,
        };
    }

    public async Task<OperationResult> ConfigureSoftDeleteAsync(
        string vaultName, string resourceGroup, string subscription,
        AzureBackupSoftDeleteState softDeleteState,
        int softDeleteRetentionDays,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        var patchData = new RecoveryServicesVaultPatch(vault.Value.Data.Location)
        {
            Properties = new RecoveryServicesVaultProperties
            {
                SecuritySettings = BuildSoftDeleteSettings(softDeleteState, softDeleteRetentionDays),
            }
        };

        var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null, $"Soft delete set to '{softDeleteState}' for vault '{vaultName}'.");
    }

    /// <summary>
    /// Builds the RSV vault security-settings payload for a soft-delete update.
    /// Extracted for regression testing: api-version 2026-02-01+ requires both
    /// <c>SoftDeleteRetentionPeriodInDays</c> and <c>EnhancedSecurityState</c> to be set
    /// whenever the state changes; RP rejects state-only patches.
    /// </summary>
    internal static RecoveryServicesSecuritySettings BuildSoftDeleteSettings(
        AzureBackupSoftDeleteState softDeleteState,
        int softDeleteRetentionDays)
    {
        var rsvSoftDeleteState = softDeleteState switch
        {
            AzureBackupSoftDeleteState.On => RecoveryServicesSoftDeleteState.Enabled,
            AzureBackupSoftDeleteState.Off => RecoveryServicesSoftDeleteState.Disabled,
            AzureBackupSoftDeleteState.AlwaysOn => RecoveryServicesSoftDeleteState.AlwaysON,
            _ => throw new ArgumentOutOfRangeException(nameof(softDeleteState), softDeleteState, "Unsupported soft delete state."),
        };

        // Mirror EnhancedSecurityState from SoftDeleteState. api-version 2026-02-01+ rejects
        // updates missing this field. AlwaysON is IRREVERSIBLE — mirror it exactly.
        var enhancedSecurityState = softDeleteState switch
        {
            AzureBackupSoftDeleteState.On => RecoveryServicesEnhancedSecurityState.Enabled,
            AzureBackupSoftDeleteState.Off => RecoveryServicesEnhancedSecurityState.Disabled,
            AzureBackupSoftDeleteState.AlwaysOn => RecoveryServicesEnhancedSecurityState.AlwaysON,
            _ => throw new ArgumentOutOfRangeException(nameof(softDeleteState), softDeleteState, "Unsupported soft delete state."),
        };

        return new RecoveryServicesSecuritySettings
        {
            SoftDeleteSettings = new RecoveryServicesSoftDeleteSettings
            {
                SoftDeleteState = rsvSoftDeleteState,
                SoftDeleteRetentionPeriodInDays = softDeleteRetentionDays,
                EnhancedSecurityState = enhancedSecurityState,
            },
        };
    }

    public async Task<OperationResult> ConfigureCrossRegionRestoreAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        // Check if CRR is already enabled — re-enabling can cause CloudInternalError on some backends.
        if (vault.Value.Data.Properties?.RedundancySettings?.CrossRegionRestore == CrossRegionRestore.Enabled)
        {
            return new OperationResult("Succeeded", null, $"Cross-Region Restore is already enabled for vault '{vaultName}'.");
        }

        // Try legacy BackupResourceConfig API first (backward-compatible), fall back to Vault PATCH
        // if the legacy API returns BMSUserErrorRedundancySettingsUseVaultApi.
        try
        {
            var configResourceId = BackupResourceConfigResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
            var configResource = armClient.GetBackupResourceConfigResource(configResourceId);
            var currentConfig = await configResource.GetAsync(cancellationToken);

            var data = currentConfig.Value.Data;

            // The BackupResourceConfig GET reliably returns the CRR state even when the
            // Vault GET RedundancySettings.CrossRegionRestore property is not populated.
            if (data.Properties.EnableCrossRegionRestore == true)
            {
                return new OperationResult("Succeeded", null, $"Cross-Region Restore is already enabled for vault '{vaultName}'.");
            }
            data.Properties.EnableCrossRegionRestore = true;

            var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
            var rgResource = armClient.GetResourceGroupResource(rgId);
            var collection = rgResource.GetBackupResourceConfigs();
            var operation = await collection.CreateOrUpdateAsync(WaitUntil.Started, vaultName, data, cancellationToken);
            await WaitForLroCompletionAsync(operation, cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == "BMSUserErrorRedundancySettingsUseVaultApi")
        {
            // Legacy API rejected — vault requires Vault PATCH API for redundancy settings.
            // Preserve any sibling RedundancySettings fields (e.g. StandardTierStorageRedundancy)
            // that the newer Recovery Services api-version requires to be present on the PATCH
            // payload. Sending a bare RedundancySettings PATCH with only CrossRegionRestore
            // populated is rejected as an incomplete PATCH after the Azure.ResourceManager.
            // RecoveryServices upgrade (state-only PATCH is no longer accepted for
            // Properties.RedundancySettings on api-version 2026-02-01+).
            var existingRedundancy = vault.Value.Data.Properties?.RedundancySettings;
            var redundancySettings = new VaultPropertiesRedundancySettings
            {
                CrossRegionRestore = CrossRegionRestore.Enabled
            };
            if (existingRedundancy?.StandardTierStorageRedundancy is { } tierRedundancy)
            {
                redundancySettings.StandardTierStorageRedundancy = tierRedundancy;
            }

            var patchData = new RecoveryServicesVaultPatch(vault.Value.Data.Location)
            {
                Properties = new RecoveryServicesVaultProperties
                {
                    RedundancySettings = redundancySettings
                }
            };

            var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
            await WaitForLroCompletionAsync(operation, cancellationToken);
        }

        return new OperationResult("Succeeded", null, $"Cross-Region Restore enabled for vault '{vaultName}'.");
    }

    public async Task<OperationResult> ConfigureMultiUserAuthorizationAsync(
        string vaultName, string resourceGroup, string subscription,
        string resourceGuardId, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(resourceGuardId), resourceGuardId));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var proxyCollection = rgResource.GetResourceGuardProxies(vaultName);

        var proxyData = new ResourceGuardProxyData(default)
        {
            Properties = new ResourceGuardProxyProperties
            {
                ResourceGuardResourceId = new ResourceIdentifier(resourceGuardId)
            }
        };

        var operation = await proxyCollection.CreateOrUpdateAsync(
            WaitUntil.Started,
            "VaultProxy",
            proxyData,
            cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null, $"Multi-User Authorization enabled on vault '{vaultName}' with Resource Guard '{resourceGuardId}'.");
    }

    public async Task<OperationResult> DisableMultiUserAuthorizationAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        var proxyResponse = await rgResource.GetResourceGuardProxyAsync(vaultName, "VaultProxy", cancellationToken);
        var operation = await proxyResponse.Value.DeleteAsync(WaitUntil.Started, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null, $"Multi-User Authorization disabled on vault '{vaultName}'.");
    }


    public async Task<OperationResult> ConfigureEncryptionAsync(
        string vaultName, string resourceGroup, string subscription,
        string keyVaultUri, string keyName, string identityType,
        string? keyVersion, string? userAssignedIdentityId,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(keyVaultUri), keyVaultUri),
            (nameof(keyName), keyName),
            (nameof(identityType), identityType));
        var isSystemAssigned = "SystemAssigned".Equals(identityType, StringComparison.OrdinalIgnoreCase);
        var isUserAssigned = "UserAssigned".Equals(identityType, StringComparison.OrdinalIgnoreCase);
        if (!isSystemAssigned && !isUserAssigned)
        {
            throw new ArgumentException(
                $"Invalid identity type '{identityType}' for CMK encryption. Supported values: 'SystemAssigned', 'UserAssigned'.");
        }

        if (isUserAssigned && string.IsNullOrWhiteSpace(userAssignedIdentityId))
        {
            throw new ArgumentException(
                "The --user-assigned-identity-id parameter is required when --identity-type is 'UserAssigned'.");
        }

        // Build the full key URI: {keyVaultUri}/keys/{keyName}[/{keyVersion}]
        var kvUri = keyVaultUri.TrimEnd('/');
        var keyUriString = string.IsNullOrEmpty(keyVersion)
            ? $"{kvUri}/keys/{keyName}"
            : $"{kvUri}/keys/{keyName}/{keyVersion}";

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken);

        var kekIdentity = new CmkKekIdentity();
        if (isSystemAssigned)
        {
            kekIdentity.UseSystemAssignedIdentity = true;
        }
        else
        {
            kekIdentity.UseSystemAssignedIdentity = false;
            kekIdentity.UserAssignedIdentity = new ResourceIdentifier(userAssignedIdentityId!);
        }

        var encryption = new VaultPropertiesEncryption
        {
            KeyUri = new Uri(keyUriString),
            KekIdentity = kekIdentity,
            InfrastructureEncryption = Azure.ResourceManager.RecoveryServices.Models.InfrastructureEncryptionState.Enabled
        };

        var patchData = new RecoveryServicesVaultPatch(vault.Value.Data.Location)
        {
            Properties = new RecoveryServicesVaultProperties
            {
                Encryption = encryption
            }
        };

        var operation = await vaultResource.UpdateAsync(WaitUntil.Started, patchData, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return new OperationResult("Succeeded", null,
            $"Customer-Managed Key encryption configured on vault '{vaultName}' using key '{keyName}' from '{kvUri}'.");
    }

    private static VaultPublicNetworkAccess ParsePublicNetworkAccess(string publicNetworkAccess) =>
        publicNetworkAccess.ToUpperInvariant() switch
        {
            "ENABLED" => VaultPublicNetworkAccess.Enabled,
            "DISABLED" => VaultPublicNetworkAccess.Disabled,
            _ => throw new ArgumentException(
                $"Invalid --public-network-access value '{publicNetworkAccess}'. Supported values: 'Enabled', 'Disabled'.")
        };

    private static BackupVaultInfo MapToVaultInfo(RecoveryServicesVaultData data, string? resourceGroup)
        => MapToVaultInfo(data, resourceGroup, VaultExpand.None, muaState: null, muaResourceGuardId: null);

    private static BackupVaultInfo MapToVaultInfo(
        RecoveryServicesVaultData data,
        string? resourceGroup,
        VaultExpand expand,
        string? muaState,
        string? muaResourceGuardId,
        bool? storageConfigCrossRegionRestore = null)
    {
        var properties = data.Properties;
        var securitySettings = properties?.SecuritySettings;
        var softDeleteSettings = securitySettings?.SoftDeleteSettings;
        var immutabilityState = securitySettings?.ImmutabilityState?.ToString();
        var identityType = data.Identity?.ManagedServiceIdentityType.ToString();
        var identityDetails = data.Identity is null
            ? null
            : new BackupVaultIdentityDetails(
                data.Identity.PrincipalId?.ToString(),
                data.Identity.TenantId?.ToString(),
                data.Identity.ManagedServiceIdentityType.ToString(),
                data.Identity.UserAssignedIdentities?.Select(static kvp => new BackupVaultUserAssignedIdentity(
                    kvp.Key.ToString(),
                    kvp.Value?.PrincipalId?.ToString(),
                    kvp.Value?.ClientId?.ToString())).ToList());

        string? crossRegionRestoreState = null;
        string? crossRegionRestoreNote = null;
        // NOTE: RSV encryption state is intentionally left null. The RSV vault GET API
        // (VaultPropertiesEncryption) does not return a first-class encryption state field —
        // only the CMK URI (when configured) and infrastructure encryption flag. We surface
        // encryptionKeyUri as returned by the service and skip the state field rather than
        // inferring a synthetic value. DPP vaults populate encryptionState authoritatively
        // from SecuritySettings.EncryptionSettings.State in DppBackupOperations.
        string? encryptionState = null;
        string? encryptionKeyUri = null;

        if ((expand & VaultExpand.Security) != 0)
        {
            encryptionKeyUri = properties?.Encryption?.KeyUri?.ToString();

            // CrossRegionRestore is part of the security posture. The vault resource and the backup storage
            // configuration can disagree, so both are reconciled.
            (crossRegionRestoreState, crossRegionRestoreNote) = ReconcileCrossRegionRestore(
                properties?.RedundancySettings?.CrossRegionRestore, storageConfigCrossRegionRestore);
        }

        return new BackupVaultInfo(
            data.Id?.ToString(),
            data.Name,
            VaultType,
            data.Location.Name,
            resourceGroup,
            properties?.ProvisioningState,
            data.Sku?.Name.ToString(),
            null,
            properties?.RedundancySettings?.StandardTierStorageRedundancy?.ToString(),
            softDeleteSettings?.SoftDeleteState?.ToString(),
            softDeleteSettings?.SoftDeleteRetentionPeriodInDays,
            immutabilityState,
            identityType,
            data.Tags?.ToDictionary(t => t.Key, t => t.Value),
            MuaState: muaState,
            MuaResourceGuardId: muaResourceGuardId,
            CrossRegionRestoreState: crossRegionRestoreState,
            EncryptionState: encryptionState,
            EncryptionKeyUri: encryptionKeyUri,
            IdentityDetails: identityDetails,
            CrossRegionRestoreNote: crossRegionRestoreNote);
    }

    /// <summary>
    /// Reconciles the Cross-Region Restore state reported by the vault resource
    /// (<c>redundancySettings.crossRegionRestore</c>) with the backup storage configuration
    /// (<c>crossRegionRestoreFlag</c>). 'disasterrecovery enable-crr' writes the storage configuration first,
    /// and the vault resource can lag or omit the state. CRR cannot be disabled once enabled, so either source
    /// reporting it enabled means it is enabled. A disagreement is explained in the returned note.
    /// </summary>
    internal static (string? State, string? Note) ReconcileCrossRegionRestore(
        CrossRegionRestore? vaultState, bool? storageConfigEnabled)
    {
        if (storageConfigEnabled is not { } configEnabled)
        {
            return (vaultState?.ToString(), null);
        }

        var configState = configEnabled ? CrossRegionRestore.Enabled : CrossRegionRestore.Disabled;
        if (vaultState is null || vaultState == configState)
        {
            return (configState.ToString(), null);
        }

        var note = $"The vault resource reports Cross-Region Restore as '{vaultState}', but the backup storage configuration " +
            $"reports it as '{configState}'. Cross-Region Restore cannot be disabled once enabled, so it is reported as " +
            "'Enabled'; the source reporting it as disabled may not have been updated yet.";
        return (CrossRegionRestore.Enabled.ToString(), note);
    }

    internal static ProtectedItemInfo MapToProtectedItemInfo(BackupProtectedItemData data)
    {
        string? protectionStatus = null;
        string? datasourceType = null;
        string? datasourceId = null;
        string? policyName = null;
        DateTimeOffset? lastBackupTime = null;
        string? container = null;
        ProtectedItemDetails? protectedItemDetails = null;

        if (data.Properties is BackupGenericProtectedItem genericItem)
        {
            datasourceType = genericItem.WorkloadType?.ToString();
            datasourceId = genericItem.SourceResourceId?.ToString();
            policyName = genericItem.PolicyId?.Name;
            container = genericItem.ContainerName;

            if (genericItem is IaasVmProtectedItem vmItem)
            {
                protectionStatus = vmItem.ProtectionStatus;
                lastBackupTime = vmItem.LastBackupOn;

                var extendedInfo = vmItem.ExtendedInfo;
                var extendedProperties = vmItem.ExtendedProperties;
                var diskExclusionProperties = extendedProperties?.DiskExclusionProperties;
                protectedItemDetails = new ProtectedItemDetails(
                    BackupManagementType: vmItem.BackupManagementType?.ToString(),
                    WorkloadType: vmItem.WorkloadType?.ToString(),
                    LastRecoverOn: vmItem.LastRecoverOn,
                    BackupSetName: vmItem.BackupSetName,
                    CreateMode: vmItem.CreateMode?.ToString(),
                    DeferredDeletedOn: vmItem.DeferredDeletedOn,
                    IsScheduledForDeferredDelete: vmItem.IsScheduledForDeferredDelete,
                    DeferredDeleteTimeRemaining: vmItem.DeferredDeleteTimeRemaining?.ToString(),
                    IsDeferredDeleteScheduleUpcoming: vmItem.IsDeferredDeleteScheduleUpcoming,
                    IsRehydrate: vmItem.IsRehydrate,
                    ResourceGuardOperationRequests: vmItem.ResourceGuardOperationRequests?.ToList(),
                    IsArchiveEnabled: vmItem.IsArchiveEnabled,
                    PolicyName: vmItem.PolicyName,
                    SoftDeleteRetentionPeriodInDays: vmItem.SoftDeleteRetentionPeriodInDays,
                    SoftDeleteRetentionPeriod: vmItem.SoftDeleteRetentionPeriod,
                    VaultId: vmItem.VaultId?.ToString(),
                    FriendlyName: vmItem.FriendlyName,
                    VirtualMachineId: vmItem.VirtualMachineId?.ToString(),
                    ProtectionStatus: vmItem.ProtectionStatus,
                    ProtectionState: vmItem.ProtectionState?.ToString(),
                    HealthStatus: vmItem.HealthStatus?.ToString(),
                    HealthDetails: vmItem.HealthDetails?.Select(MapToProtectedItemHealthDetails).ToList(),
                    KpisHealths: vmItem.KpisHealths?.ToDictionary(
                        static kpi => kpi.Key,
                        static kpi => new ProtectedItemKpiHealthDetails(
                            kpi.Value?.ResourceHealthStatus?.ToString(),
                            kpi.Value?.ResourceHealthDetails?.Select(MapToProtectedItemHealthDetails).ToList())),
                    LastBackupStatus: vmItem.LastBackupStatus,
                    ProtectedItemDataId: vmItem.ProtectedItemDataId,
                    PolicyType: vmItem.PolicyType,
                    LastBackupOn: vmItem.LastBackupOn,
                    OldestRecoverOn: extendedInfo?.OldestRecoverOn,
                    OldestRecoveryPointInVault: extendedInfo?.OldestRecoveryPointInVault,
                    OldestRecoveryPointInArchive: extendedInfo?.OldestRecoveryPointInArchive,
                    NewestRecoveryPointInArchive: extendedInfo?.NewestRecoveryPointInArchive,
                    RecoveryPointCount: extendedInfo?.RecoveryPointCount,
                    IsPolicyInconsistent: extendedInfo?.IsPolicyInconsistent,
                    ExtendedProperties: extendedProperties is null
                        ? null
                        : new ProtectedItemExtendedProperties(
                            diskExclusionProperties is null
                                ? null
                                : new ProtectedItemDiskExclusionProperties(
                                    diskExclusionProperties.DiskLunList?.ToList(),
                                    diskExclusionProperties.IsInclusionList),
                            extendedProperties.LinuxVmApplicationName));

            }
            else if (genericItem is VmWorkloadProtectedItem workloadItem)
            {
                protectionStatus = workloadItem.ProtectionState?.ToString();
                lastBackupTime = workloadItem.LastBackupOn;
                datasourceType = workloadItem.WorkloadType?.ToString();
                protectedItemDetails = new ProtectedItemDetails(
                    BackupManagementType: genericItem.BackupManagementType?.ToString(),
                    WorkloadType: datasourceType,
                    LastRecoverOn: null,
                    BackupSetName: null,
                    CreateMode: null,
                    DeferredDeletedOn: null,
                    IsScheduledForDeferredDelete: null,
                    DeferredDeleteTimeRemaining: null,
                    IsDeferredDeleteScheduleUpcoming: null,
                    IsRehydrate: null,
                    ResourceGuardOperationRequests: null,
                    IsArchiveEnabled: null,
                    PolicyName: policyName,
                    SoftDeleteRetentionPeriodInDays: null,
                    SoftDeleteRetentionPeriod: null,
                    VaultId: null,
                    FriendlyName: null,
                    VirtualMachineId: null,
                    ProtectionStatus: protectionStatus,
                    ProtectionState: workloadItem.ProtectionState?.ToString(),
                    HealthStatus: null,
                    HealthDetails: null,
                    KpisHealths: null,
                    LastBackupStatus: workloadItem.LastBackupStatus?.ToString(),
                    ProtectedItemDataId: null,
                    PolicyType: null,
                    LastBackupOn: lastBackupTime,
                    OldestRecoverOn: null,
                    OldestRecoveryPointInVault: null,
                    OldestRecoveryPointInArchive: null,
                    NewestRecoveryPointInArchive: null,
                    RecoveryPointCount: null,
                    IsPolicyInconsistent: null,
                    ExtendedProperties: null);
            }
            else if (genericItem is FileshareProtectedItem fileShareItem)
            {
                protectionStatus = fileShareItem.ProtectionState?.ToString();
                lastBackupTime = fileShareItem.LastBackupOn;
                protectedItemDetails = new ProtectedItemDetails(
                    BackupManagementType: genericItem.BackupManagementType?.ToString(),
                    WorkloadType: datasourceType,
                    LastRecoverOn: fileShareItem.LastRecoverOn,
                    BackupSetName: fileShareItem.BackupSetName,
                    CreateMode: fileShareItem.CreateMode?.ToString(),
                    DeferredDeletedOn: null,
                    IsScheduledForDeferredDelete: null,
                    DeferredDeleteTimeRemaining: null,
                    IsDeferredDeleteScheduleUpcoming: null,
                    IsRehydrate: null,
                    ResourceGuardOperationRequests: fileShareItem.ResourceGuardOperationRequests?.ToList(),
                    IsArchiveEnabled: fileShareItem.IsArchiveEnabled,
                    PolicyName: fileShareItem.PolicyName ?? policyName,
                    SoftDeleteRetentionPeriodInDays: null,
                    SoftDeleteRetentionPeriod: null,
                    VaultId: fileShareItem.VaultId?.ToString(),
                    FriendlyName: fileShareItem.FriendlyName,
                    VirtualMachineId: null,
                    ProtectionStatus: protectionStatus,
                    ProtectionState: fileShareItem.ProtectionState?.ToString(),
                    HealthStatus: null,
                    HealthDetails: null,
                    KpisHealths: null,
                    LastBackupStatus: fileShareItem.LastBackupStatus,
                    ProtectedItemDataId: null,
                    PolicyType: null,
                    LastBackupOn: lastBackupTime,
                    OldestRecoverOn: null,
                    OldestRecoveryPointInVault: null,
                    OldestRecoveryPointInArchive: null,
                    NewestRecoveryPointInArchive: null,
                    RecoveryPointCount: null,
                    IsPolicyInconsistent: null,
                    ExtendedProperties: null);
            }
        }

        return new ProtectedItemInfo(
            data.Id?.ToString(),
            data.Name,
            VaultType,
            protectionStatus,
            datasourceType,
            datasourceId,
            policyName,
            lastBackupTime,
            container,
            protectedItemDetails);
    }

    private static ProtectedItemHealthDetails MapToProtectedItemHealthDetails(ResourceHealthDetails details) =>
        new(details.Code, details.Title, details.Message, details.Recommendations?.ToList());

    private static BackupPolicyInfo MapToPolicyInfo(BackupProtectionPolicyData data)
    {
        string? workloadType = null;
        int? protectedItemsCount = null;
        string? scheduleFrequency = null;
        string? scheduleTime = null;
        int? dailyRetentionDays = null;
        BackupPolicyDetails? details = null;

        if (data.Properties is BackupGenericProtectionPolicy genericPolicy)
        {
            protectedItemsCount = genericPolicy.ProtectedItemsCount;
            string? backupManagementType = null;
            var resourceGuardOperationRequests = genericPolicy.ResourceGuardOperationRequests?.ToList();

            if (genericPolicy is IaasVmProtectionPolicy vmPolicy)
            {
                workloadType = "AzureIaasVM";
                backupManagementType = "AzureIaasVM";
                var schedulePolicy = MapSchedulePolicy(vmPolicy.SchedulePolicy);
                var retentionPolicy = MapRetentionPolicy(vmPolicy.RetentionPolicy);
                scheduleFrequency = schedulePolicy?.ScheduleRunFrequency;
                scheduleTime = schedulePolicy?.ScheduleRunTimes?.FirstOrDefault();
                dailyRetentionDays = GetDailyRetentionDays(vmPolicy.RetentionPolicy);

                details = new BackupPolicyDetails(
                    BackupManagementType: backupManagementType,
                    WorkloadType: workloadType,
                    ProtectedItemsCount: protectedItemsCount,
                    ResourceGuardOperationRequests: resourceGuardOperationRequests,
                    TimeZone: vmPolicy.TimeZone,
                    PolicyType: vmPolicy.PolicyType?.ToString(),
                    SnapshotConsistencyType: vmPolicy.SnapshotConsistencyType?.ToString(),
                    InstantRPRetentionRangeInDays: vmPolicy.InstantRPRetentionRangeInDays,
                    InstantRPResourceGroupNamePrefix: vmPolicy.InstantRPDetails?.AzureBackupRGNamePrefix,
                    InstantRPResourceGroupNameSuffix: vmPolicy.InstantRPDetails?.AzureBackupRGNameSuffix,
                    MakePolicyConsistent: null,
                    Settings: null,
                    SchedulePolicy: schedulePolicy,
                    RetentionPolicy: retentionPolicy,
                    TieringPolicies: MapTieringPolicies(vmPolicy.TieringPolicy),
                    SubProtectionPolicies: null);
            }
            else if (genericPolicy is FileShareProtectionPolicy fsPolicy)
            {
                workloadType = "AzureFileShare";
                backupManagementType = "AzureStorage";
                var schedulePolicy = MapSchedulePolicy(fsPolicy.SchedulePolicy);
                var retentionPolicy = MapRetentionPolicy(fsPolicy.RetentionPolicy);
                scheduleFrequency = schedulePolicy?.ScheduleRunFrequency;
                scheduleTime = schedulePolicy?.ScheduleRunTimes?.FirstOrDefault();
                dailyRetentionDays = GetDailyRetentionDays(fsPolicy.RetentionPolicy);

                details = new BackupPolicyDetails(
                    BackupManagementType: backupManagementType,
                    WorkloadType: fsPolicy.WorkLoadType?.ToString() ?? workloadType,
                    ProtectedItemsCount: protectedItemsCount,
                    ResourceGuardOperationRequests: resourceGuardOperationRequests,
                    TimeZone: fsPolicy.TimeZone,
                    PolicyType: null,
                    SnapshotConsistencyType: null,
                    InstantRPRetentionRangeInDays: null,
                    InstantRPResourceGroupNamePrefix: null,
                    InstantRPResourceGroupNameSuffix: null,
                    MakePolicyConsistent: null,
                    Settings: null,
                    SchedulePolicy: schedulePolicy,
                    RetentionPolicy: retentionPolicy,
                    TieringPolicies: null,
                    SubProtectionPolicies: null);
            }
            else if (genericPolicy is VmWorkloadProtectionPolicy wlPolicy)
            {
                workloadType = wlPolicy.WorkLoadType?.ToString();
                backupManagementType = "AzureWorkload";
                var subProtectionPolicies = MapSubProtectionPolicies(wlPolicy.SubProtectionPolicy);
                var fullSubPolicy = wlPolicy.SubProtectionPolicy?.FirstOrDefault(
                    s => string.Equals(s.PolicyType?.ToString(), "Full", StringComparison.OrdinalIgnoreCase));
                var fullSchedulePolicy = MapSchedulePolicy(fullSubPolicy?.SchedulePolicy);
                scheduleFrequency = fullSchedulePolicy?.ScheduleRunFrequency;
                scheduleTime = fullSchedulePolicy?.ScheduleRunTimes?.FirstOrDefault();
                dailyRetentionDays = GetDailyRetentionDays(fullSubPolicy?.RetentionPolicy);

                details = new BackupPolicyDetails(
                    BackupManagementType: backupManagementType,
                    WorkloadType: workloadType,
                    ProtectedItemsCount: protectedItemsCount,
                    ResourceGuardOperationRequests: resourceGuardOperationRequests,
                    TimeZone: wlPolicy.Settings?.TimeZone,
                    PolicyType: null,
                    SnapshotConsistencyType: null,
                    InstantRPRetentionRangeInDays: null,
                    InstantRPResourceGroupNamePrefix: null,
                    InstantRPResourceGroupNameSuffix: null,
                    MakePolicyConsistent: wlPolicy.DoesMakePolicyConsistent,
                    Settings: wlPolicy.Settings is null
                        ? null
                        : new BackupPolicyWorkloadSettings(
                            wlPolicy.Settings.TimeZone,
                            wlPolicy.Settings.IsCompression,
                            wlPolicy.Settings.IsSqlCompression),
                    SchedulePolicy: null,
                    RetentionPolicy: null,
                    TieringPolicies: null,
                    SubProtectionPolicies: subProtectionPolicies);
            }
        }

        return new BackupPolicyInfo(
            data.Id?.ToString(),
            data.Name,
            VaultType,
            workloadType != null ? [workloadType] : null,
            protectedItemsCount,
            scheduleFrequency,
            scheduleTime,
            dailyRetentionDays,
            details);
    }

    private static string FormatRunTime(DateTimeOffset time) => time.ToString("HH:mm");

    private static BackupPolicyHourlySchedule? MapHourlySchedule(BackupHourlySchedule? hourly) =>
        hourly is null
            ? null
            : new BackupPolicyHourlySchedule(
                hourly.Interval,
                hourly.ScheduleWindowStartOn?.ToString("HH:mm"),
                hourly.ScheduleWindowDuration);

    private static BackupPolicySchedule? MapSchedulePolicy(BackupSchedulePolicy? schedule)
    {
        switch (schedule)
        {
            case SimpleSchedulePolicy simple:
                return new BackupPolicySchedule(
                    SchedulePolicyType: "SimpleSchedulePolicy",
                    ScheduleRunFrequency: simple.ScheduleRunFrequency?.ToString(),
                    ScheduleRunDays: simple.ScheduleRunDays?.Select(static d => d.ToString()).ToList(),
                    ScheduleRunTimes: simple.ScheduleRunTimes?.Select(FormatRunTime).ToList(),
                    ScheduleWeeklyFrequency: simple.ScheduleWeeklyFrequency,
                    HourlySchedule: MapHourlySchedule(simple.HourlySchedule));
            case SimpleSchedulePolicyV2 v2:
                return new BackupPolicySchedule(
                    SchedulePolicyType: "SimpleSchedulePolicyV2",
                    ScheduleRunFrequency: v2.ScheduleRunFrequency?.ToString(),
                    ScheduleRunDays: v2.WeeklySchedule?.ScheduleRunDays?.Select(static d => d.ToString()).ToList(),
                    ScheduleRunTimes: v2.ScheduleRunTimes?.Select(FormatRunTime).ToList(),
                    ScheduleWeeklyFrequency: null,
                    HourlySchedule: MapHourlySchedule(v2.HourlySchedule));
            default:
                return null;
        }
    }


    private static IReadOnlyList<string>? MapDaysOfMonth(RetentionScheduleFormat? formatType, IEnumerable<BackupDay>? days)
    {
        if (formatType != RetentionScheduleFormat.Daily || days is null)
        {
            return null;
        }

        var mapped = days
            .Select(static d => d.IsLast == true ? "Last" : d.Date?.ToString() ?? string.Empty)
            .Where(static value => !string.IsNullOrEmpty(value))
            .ToList();
        return mapped.Count > 0 ? mapped : null;
    }

    private static BackupPolicyRetention? MapRetentionPolicy(BackupRetentionPolicy? retention)
    {
        switch (retention)
        {
            case SimpleRetentionPolicy simple:
                return new BackupPolicyRetention(
                    RetentionPolicyType: "SimpleRetentionPolicy",
                    SimpleRetentionDurationCount: simple.RetentionDuration?.Count,
                    SimpleRetentionDurationType: simple.RetentionDuration?.DurationType?.ToString(),
                    Schedules: null);
            case LongTermRetentionPolicy longTerm:
                var schedules = new List<BackupPolicyRetentionSchedule>();
                if (longTerm.DailySchedule is { } daily)
                {
                    schedules.Add(new BackupPolicyRetentionSchedule(
                        Frequency: "Daily",
                        RetentionScheduleFormatType: null,
                        RetentionTimes: daily.RetentionTimes?.Select(FormatRunTime).ToList(),
                        DurationCount: daily.RetentionDuration?.Count,
                        DurationType: daily.RetentionDuration?.DurationType?.ToString(),
                        DaysOfWeek: null,
                        WeeksOfMonth: null,
                        MonthsOfYear: null,
                        DaysOfMonth: null));
                }

                if (longTerm.WeeklySchedule is { } weekly)
                {
                    schedules.Add(new BackupPolicyRetentionSchedule(
                        Frequency: "Weekly",
                        RetentionScheduleFormatType: null,
                        RetentionTimes: weekly.RetentionTimes?.Select(FormatRunTime).ToList(),
                        DurationCount: weekly.RetentionDuration?.Count,
                        DurationType: weekly.RetentionDuration?.DurationType?.ToString(),
                        DaysOfWeek: weekly.DaysOfTheWeek?.Select(static d => d.ToString()).ToList(),
                        WeeksOfMonth: null,
                        MonthsOfYear: null,
                        DaysOfMonth: null));
                }

                if (longTerm.MonthlySchedule is { } monthly)
                {
                    schedules.Add(new BackupPolicyRetentionSchedule(
                        Frequency: "Monthly",
                        RetentionScheduleFormatType: monthly.RetentionScheduleFormatType?.ToString(),
                        RetentionTimes: monthly.RetentionTimes?.Select(FormatRunTime).ToList(),
                        DurationCount: monthly.RetentionDuration?.Count,
                        DurationType: monthly.RetentionDuration?.DurationType?.ToString(),
                        DaysOfWeek: monthly.RetentionScheduleWeekly?.DaysOfTheWeek?.Select(static d => d.ToString()).ToList(),
                        WeeksOfMonth: monthly.RetentionScheduleWeekly?.WeeksOfTheMonth?.Select(static w => w.ToString()).ToList(),
                        MonthsOfYear: null,
                        DaysOfMonth: MapDaysOfMonth(monthly.RetentionScheduleFormatType, monthly.RetentionScheduleDailyDaysOfTheMonth)));
                }

                if (longTerm.YearlySchedule is { } yearly)
                {
                    schedules.Add(new BackupPolicyRetentionSchedule(
                        Frequency: "Yearly",
                        RetentionScheduleFormatType: yearly.RetentionScheduleFormatType?.ToString(),
                        RetentionTimes: yearly.RetentionTimes?.Select(FormatRunTime).ToList(),
                        DurationCount: yearly.RetentionDuration?.Count,
                        DurationType: yearly.RetentionDuration?.DurationType?.ToString(),
                        DaysOfWeek: yearly.RetentionScheduleWeekly?.DaysOfTheWeek?.Select(static d => d.ToString()).ToList(),
                        WeeksOfMonth: yearly.RetentionScheduleWeekly?.WeeksOfTheMonth?.Select(static w => w.ToString()).ToList(),
                        MonthsOfYear: yearly.MonthsOfYear?.Select(static m => m.ToString()).ToList(),
                        DaysOfMonth: MapDaysOfMonth(yearly.RetentionScheduleFormatType, yearly.RetentionScheduleDailyDaysOfTheMonth)));
                }

                return new BackupPolicyRetention(
                    RetentionPolicyType: "LongTermRetentionPolicy",
                    SimpleRetentionDurationCount: null,
                    SimpleRetentionDurationType: null,
                    Schedules: schedules.Count > 0 ? schedules : null);
            default:
                return null;
        }
    }

    private static int? GetDailyRetentionDays(BackupRetentionPolicy? retention) =>
        retention is LongTermRetentionPolicy longTerm ? longTerm.DailySchedule?.RetentionDuration?.Count : null;

    private static IReadOnlyList<BackupPolicyTiering>? MapTieringPolicies(IDictionary<string, BackupTieringPolicy>? tiering)
    {
        if (tiering is null || tiering.Count == 0)
        {
            return null;
        }

        return tiering.Select(static kvp => new BackupPolicyTiering(
            kvp.Key,
            kvp.Value?.TieringMode?.ToString(),
            kvp.Value?.DurationValue,
            kvp.Value?.DurationType?.ToString())).ToList();
    }

    private static IReadOnlyList<BackupPolicySubProtection>? MapSubProtectionPolicies(IList<SubProtectionPolicy>? subPolicies)
    {
        if (subPolicies is null || subPolicies.Count == 0)
        {
            return null;
        }

        return subPolicies.Select(static sub => new BackupPolicySubProtection(
            sub.PolicyType?.ToString(),
            MapSchedulePolicy(sub.SchedulePolicy),
            MapRetentionPolicy(sub.RetentionPolicy),
            MapTieringPolicies(sub.TieringPolicy),
            sub.SnapshotBackupAdditionalDetails?.InstantRpRetentionRangeInDays)).ToList();
    }

    internal static BackupJobInfo MapToJobInfo(BackupJobData data, bool includeDiagnostics = false)
    {
        string? operation = null;
        string? status = null;
        DateTimeOffset? startTime = null;
        DateTimeOffset? endTime = null;
        string? entityFriendlyName = null;

        if (data.Properties is BackupGenericJob genericJob)
        {
            operation = genericJob.Operation;
            status = genericJob.Status;
            startTime = genericJob.StartOn;
            endTime = genericJob.EndOn;
            entityFriendlyName = genericJob.EntityFriendlyName;
        }

        var job = new BackupJobInfo(
            data.Id?.ToString(),
            data.Name,
            VaultType,
            operation,
            status,
            startTime,
            endTime,
            null,
            entityFriendlyName);

        return includeDiagnostics ? BackupJobDiagnostics.AddRsvDiagnostics(job, data.Properties) : job;
    }

    private static RecoveryPointInfo MapToRecoveryPointInfo(BackupRecoveryPointData data)
    {
        DateTimeOffset? rpTime = null;
        string? rpType = null;

        if (data.Properties is IaasVmRecoveryPoint vmRp)
        {
            rpType = vmRp.RecoveryPointType;
            rpTime = vmRp.RecoveryPointOn;
        }
        else if (data.Properties is WorkloadRecoveryPoint workloadRp)
        {
            rpType = workloadRp.RestorePointType?.ToString();
            rpTime = workloadRp.RecoveryPointCreatedOn;
        }
        else if (data.Properties is GenericRecoveryPoint genRp)
        {
            rpType = genRp.RecoveryPointType;
            rpTime = genRp.RecoveryPointOn;
        }

        return new RecoveryPointInfo(
            data.Id?.ToString(),
            data.Name,
            VaultType,
            rpTime,
            rpType);
    }

    private static string? ExtractOperationIdFromResponse(Response response)
    {
        if (response.Headers.TryGetValue("Azure-AsyncOperation", out var asyncOpUrl) && !string.IsNullOrEmpty(asyncOpUrl))
        {
            var uri = new Uri(asyncOpUrl);
            var segments = uri.AbsolutePath.Split('/');
            return segments.Length > 0 ? segments[^1] : null;
        }

        return null;
    }

    private static async Task<string?> FindLatestJobIdAsync(
        ArmClient armClient, string subscription, string resourceGroup,
        string vaultName, string operationType, CancellationToken cancellationToken)
    {
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var jobCollection = rgResource.GetBackupJobs(vaultName);

        await foreach (var job in jobCollection.GetAllAsync(cancellationToken: cancellationToken))
        {
            if (job.Data.Properties is BackupGenericJob genericJob)
            {
                if (genericJob.StartOn.HasValue &&
                    genericJob.StartOn.Value > DateTimeOffset.UtcNow.AddMinutes(-2) &&
                    string.Equals(genericJob.Operation, operationType, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(genericJob.Status, "InProgress", StringComparison.OrdinalIgnoreCase))
                {
                    return job.Data.Name;
                }
            }
        }

        return null;
    }

    public async Task<OperationResult> UndeleteProtectedItemAsync(
        string vaultName, string resourceGroup, string subscription,
        string datasourceId, string? containerName, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(datasourceId), datasourceId));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        // Find the soft-deleted protected item by datasource ID
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        BackupProtectedItemData? matchedItemData = null;

        // For RSV in-guest workloads (SQL/HANA), datasourceId is the protectable item name,
        // not an ARM ID. In that case, --container is required to build the item identifier directly.
        if (!datasourceId.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(containerName))
            {
                throw new ArgumentException(
                    $"The --container parameter is required when --datasource-id is a protectable item name ('{datasourceId}'). " +
                    "Use 'azurebackup protectableitem list' to discover containers and item names.");
            }

            // Build the protected item resource ID directly from container + item name
            var directItemId = BackupProtectedItemResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, containerName, datasourceId);
            var directItemResource = armClient.GetBackupProtectedItemResource(directItemId);
            var directItem = await directItemResource.GetAsync(cancellationToken: cancellationToken);
            matchedItemData = directItem.Value.Data;
        }
        else if (!string.IsNullOrEmpty(containerName))
        {
            // When --container is provided with an ARM ID, use it for direct lookup
            // to avoid ambiguity (e.g., multiple file shares under one storage account).
            var derivedItemName = RsvNamingHelper.DeriveProtectedItemName(datasourceId);
            var directItemId = BackupProtectedItemResource.CreateResourceIdentifier(
                subscription, resourceGroup, vaultName, FabricName, containerName, derivedItemName);
            var directItemResource = armClient.GetBackupProtectedItemResource(directItemId);
            var directItem = await directItemResource.GetAsync(cancellationToken: cancellationToken);
            matchedItemData = directItem.Value.Data;
        }
        else
        {
            // ARM ID path without --container: list all protected items and match by SourceResourceId.
            // Prefer exact matches; only allow prefix matches when unambiguous.
            var exactMatches = new List<BackupProtectedItemData>();
            var prefixMatches = new List<BackupProtectedItemData>();
            await foreach (var item in rgResource.GetBackupProtectedItemsAsync(vaultName, cancellationToken: cancellationToken))
            {
                if (item.Data.Properties is BackupGenericProtectedItem genericItem)
                {
                    var sourceId = genericItem.SourceResourceId?.ToString();
                    if (sourceId is null)
                    {
                        continue;
                    }

                    if (string.Equals(sourceId, datasourceId, StringComparison.OrdinalIgnoreCase))
                    {
                        exactMatches.Add(item.Data);
                    }
                    else if (datasourceId.StartsWith(sourceId, StringComparison.OrdinalIgnoreCase))
                    {
                        prefixMatches.Add(item.Data);
                    }
                }
            }

            if (exactMatches.Count == 1)
            {
                matchedItemData = exactMatches[0];
            }
            else if (exactMatches.Count > 1)
            {
                throw new ArgumentException(
                    $"Multiple protected items found with datasource ID '{datasourceId}' in vault '{vaultName}'. " +
                    "Provide --container to disambiguate.");
            }
            else if (prefixMatches.Count == 1)
            {
                matchedItemData = prefixMatches[0];
            }
            else if (prefixMatches.Count > 1)
            {
                throw new ArgumentException(
                    $"Multiple protected items match datasource ID '{datasourceId}' in vault '{vaultName}' " +
                    "(shared storage account prefix). Provide a more specific datasource ID or --container to disambiguate.");
            }
        }

        if (matchedItemData is null)
        {
            throw new KeyNotFoundException(
                $"No protected item found with datasource ID '{datasourceId}' in vault '{vaultName}'. " +
                "Verify the datasource ID is correct and the item exists in this vault.");
        }

        var vaultResourceId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultResourceId);
        var vault = await vaultResource.GetAsync(cancellationToken: cancellationToken);
        var vaultLocation = vault.Value.Data.Location;

        // Extract container and item name from the matched item's resource ID
        var matchedItemId = matchedItemData.Id!;
        var matchedContainerName = containerName ?? ExtractContainerName(matchedItemId.ToString());
        var matchedItemName = matchedItemId.Name;

        var protectedItemId = BackupProtectedItemResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, FabricName, matchedContainerName, matchedItemName);

        // Set IsRehydrate on the matched item's existing properties to preserve
        // the full protection definition (PolicyId, ContainerName, etc.).
        if (matchedItemData.Properties is not BackupGenericProtectedItem existingProperties)
        {
            throw new ArgumentException(
                "The matched protected item does not contain properties required to perform undelete.");
        }

        existingProperties.IsRehydrate = true;

        var protectedItemData = new BackupProtectedItemData(vaultLocation)
        {
            Properties = existingProperties
        };

        var protectedItemResource = armClient.GetBackupProtectedItemResource(protectedItemId);
        var operation = await protectedItemResource.UpdateAsync(WaitUntil.Started, protectedItemData, cancellationToken);
        var operationId = ExtractOperationIdFromResponse(operation.GetRawResponse());

        return new OperationResult("Accepted", JobId: null,
            string.IsNullOrEmpty(operationId)
                ? $"Restore of soft-deleted protected item for datasource '{datasourceId}' has been started in vault '{vaultName}'. Use 'azurebackup protecteditem get' to verify."
                : $"Restore of soft-deleted protected item for datasource '{datasourceId}' has been started in vault '{vaultName}'. Operation id '{operationId}' tracks the request (it is not a backup job id); use 'azurebackup protecteditem get' to verify.",
            OperationId: operationId);
    }

    /// <summary>
    /// Extracts the container name from a full RSV protected item resource ID.
    /// Format: .../protectionContainers/{containerName}/protectedItems/{itemName}
    /// </summary>
    private static string ExtractContainerName(string resourceId)
    {
        const string marker = "/protectionContainers/";
        var idx = resourceId.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            throw new ArgumentException($"Cannot extract container name from resource ID: {resourceId}");
        }

        var start = idx + marker.Length;
        var end = resourceId.IndexOf("/protectedItems/", start, StringComparison.OrdinalIgnoreCase);
        if (end < 0)
        {
            throw new ArgumentException($"Cannot extract container name from resource ID: {resourceId}");
        }

        return resourceId[start..end];
    }

    /// <summary>
    /// Polls the RSV ConfigureBackup job to a terminal state and builds a
    /// <see cref="ProtectResult"/> reflecting the actual job outcome. RSV protection is
    /// asynchronous; the protect PUT only accepts the request, so MCP must follow up by
    /// reading the job until it reports success or failure. If polling exceeds the timeout
    /// the result is returned with status <c>InProgress</c> and the job id, so the caller
    /// can continue monitoring with <c>azurebackup job get</c>.
    /// </summary>
    private static async Task<ProtectResult> BuildRsvProtectResultAsync(
        ArmClient armClient, string subscription, string resourceGroup, string vaultName,
        string protectedItemName, string? jobId, string? operationId, string operationDescription,
        CancellationToken cancellationToken)
    {
        // Only a genuine ConfigureBackup job id (found via FindLatestJobIdAsync) can be polled
        // or queried with 'azurebackup job get'. The async operation id from the PUT response is
        // NOT a job id, so when no job is available we surface it separately as OperationId and
        // avoid polling a non-existent job (which previously wasted the full 12-minute budget and
        // returned a "jobId" that 'azurebackup job get' could not resolve).
        if (string.IsNullOrEmpty(jobId))
        {
            var acceptedMessage = string.IsNullOrEmpty(operationId)
                ? $"{operationDescription} initiated. Use 'azurebackup protecteditem get' to verify."
                : $"{operationDescription} initiated. Operation id '{operationId}' tracks the request " +
                  "(it is not a backup job id); use 'azurebackup protecteditem get' to verify.";

            return new ProtectResult(
                "Accepted",
                protectedItemName,
                JobId: null,
                acceptedMessage,
                OperationId: operationId);
        }

        var finalJob = await WaitForJobAsync(
            armClient, subscription, resourceGroup, vaultName, jobId, cancellationToken);

        if (finalJob == null)
        {
            return new ProtectResult(
                "InProgress",
                protectedItemName,
                jobId,
                $"{operationDescription} is still running after the polling budget elapsed. " +
                $"Use 'azurebackup job get --job {jobId}' to continue monitoring.",
                OperationId: operationId);
        }

        var status = finalJob.Status ?? "Unknown";
        var errorMessage = ExtractJobErrorMessage(finalJob);
        var isFailure = status.Contains("Fail", StringComparison.OrdinalIgnoreCase) ||
                        status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase);

        var message = isFailure
            ? $"{operationDescription} failed: {errorMessage ?? status}. See 'azurebackup job get --job {jobId}' for details."
            : $"{operationDescription} status: {status}. Use 'azurebackup protecteditem get' to verify the protected item.";

        return new ProtectResult(
            status,
            protectedItemName,
            jobId,
            message,
            ProtectionStatus: null,
            ErrorMessage: isFailure ? errorMessage ?? status : null,
            OperationId: operationId);
    }

    /// <summary>
    /// Polls a Recovery Services backup job until it reaches a terminal state. Returns the
    /// final <see cref="BackupGenericJob"/> on completion, or <c>null</c> if the job did not
    /// reach a terminal state within the polling budget. ConfigureBackup jobs typically
    /// finish in 2-10 minutes, so a 12-minute budget with 10-second intervals balances
    /// responsiveness and tolerance for slow operations.
    /// </summary>
    private static async Task<BackupGenericJob?> WaitForJobAsync(
        ArmClient armClient, string subscription, string resourceGroup, string vaultName,
        string jobId, CancellationToken cancellationToken)
    {
        const int maxAttempts = 72;          // 72 * 10s = 12 minutes
        var pollDelay = TimeSpan.FromSeconds(10);

        var jobResourceId = BackupJobResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, jobId);
        var jobResource = armClient.GetBackupJobResource(jobResourceId);

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                var jobResponse = await jobResource.GetAsync(cancellationToken);
                if (jobResponse.Value.Data.Properties is BackupGenericJob job &&
                    !string.IsNullOrEmpty(job.Status) &&
                    !job.Status.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
                {
                    return job;
                }
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                // Job entry not yet visible; keep polling.
            }

            await Task.Delay(pollDelay, cancellationToken);
        }

        return null;
    }

    private static string? ExtractJobErrorMessage(BackupGenericJob job)
    {
        switch (job)
        {
            case IaasVmBackupJob vm when vm.ErrorDetails.Count > 0:
                return FirstNonEmpty(vm.ErrorDetails[0].ErrorString, vm.ErrorDetails[0].ErrorTitle);
            case IaasVmBackupJobV2 vm2 when vm2.ErrorDetails.Count > 0:
                return FirstNonEmpty(vm2.ErrorDetails[0].ErrorString, vm2.ErrorDetails[0].ErrorTitle);
            case StorageBackupJob storage when storage.ErrorDetails.Count > 0:
                return storage.ErrorDetails[0].ErrorString;
            case WorkloadBackupJob wl when wl.ErrorDetails.Count > 0:
                return FirstNonEmpty(wl.ErrorDetails[0].ErrorString, wl.ErrorDetails[0].ErrorTitle);
            default:
                return null;
        }
    }

    private static string? FirstNonEmpty(string? primary, string? fallback) =>
        string.IsNullOrEmpty(primary) ? fallback : primary;

    public async Task<List<ProtectableItemInfo>> ListProtectableItemsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? workloadType, string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        var filter = BuildProtectableItemFilter(workloadType);

        var items = new List<ProtectableItemInfo>();
        await foreach (var item in rgResource.GetBackupProtectableItemsAsync(vaultName, filter: filter, cancellationToken: cancellationToken))
        {
            items.Add(MapToProtectableItemInfo(item));
        }

        return items;
    }

    // Builds the OData $filter for GetBackupProtectableItems. Azure File shares are surfaced
    // under the 'AzureStorage' backup management type (not 'AzureWorkload') and are not further
    // discriminated by a workloadType clause, so an AzureFileShare request must route to
    // AzureStorage; otherwise the register -> inquire -> list flow would return no file shares.
    internal static string BuildProtectableItemFilter(string? workloadType)
    {
        if (string.IsNullOrEmpty(workloadType))
        {
            return "backupManagementType eq 'AzureWorkload'";
        }

        var normalizedType = NormalizeWorkloadTypeForFilter(workloadType);
        if (string.Equals(normalizedType, "AzureFileShare", StringComparison.OrdinalIgnoreCase))
        {
            return "backupManagementType eq 'AzureStorage'";
        }

        return $"backupManagementType eq 'AzureWorkload' and workloadType eq '{normalizedType}'";
    }

    public async Task<List<ProtectableItemInfo>> ListDiscoveredProtectableItemsAsync(
        string vaultName, string resourceGroup, string subscription,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        var items = new List<ProtectableItemInfo>();

        // Query protectable items: AzureWorkload (SQL, HANA, SAP ASE) and AzureStorage (file shares)
        string[] filters = ["backupManagementType eq 'AzureWorkload'", "backupManagementType eq 'AzureStorage'"];

        foreach (var filter in filters)
        {
            try
            {
                await foreach (var item in rgResource.GetBackupProtectableItemsAsync(
                    vaultName, filter: filter, cancellationToken: cancellationToken))
                {
                    items.Add(MapToProtectableItemInfo(item));
                }
            }
            catch (RequestFailedException ex) when (ex.Status is 404)
            {
                // Vault may not have registered containers for this backup management type — skip
            }
        }

        return items;
    }

    public async Task<BackupContainerInfo?> GetContainerAsync(
        string vaultName, string resourceGroup, string subscription, string containerName,
        string? tenant, CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(containerName), containerName));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);

        try
        {
            var response = await rgResource.GetBackupProtectionContainerAsync(vaultName, FabricName, containerName, cancellationToken);
            return MapContainer(response.Value.Data);
        }
        catch (RequestFailedException reqEx) when (reqEx.Status == 404)
        {
            // Not registered - callers rely on null to signal the idempotency case.
            return null;
        }
    }

    private static BackupContainerInfo MapContainer(BackupProtectionContainerData data)
    {
        var props = data.Properties;
        string? sourceResourceId = null;
        int? protectedItemCount = null;

        if (props is StorageContainer storage)
        {
            sourceResourceId = storage.SourceResourceId?.ToString();
            protectedItemCount = (int?)storage.ProtectedItemCount;
        }

        return new BackupContainerInfo(
            Name: data.Name,
            FriendlyName: props?.FriendlyName,
            ContainerType: props?.GetType().Name,
            BackupManagementType: props?.BackupManagementType?.ToString(),
            SourceResourceId: sourceResourceId,
            RegistrationStatus: props?.RegistrationStatus,
            HealthStatus: props?.HealthStatus,
            ProtectedItemCount: protectedItemCount);
    }

    public async Task<List<ProtectableContainerInfo>> ListAvailableContainersAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string? filter,
        string? storageAccount,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var containers = new List<ProtectableContainerInfo>();

        await foreach (var container in rgResource.GetProtectableContainersAsync(
            vaultName, FabricName, filter, cancellationToken))
        {
            var properties = container.Properties;
            var info = new ProtectableContainerInfo(
                container.Name,
                properties?.FriendlyName,
                GetProtectableContainerType(properties),
                properties?.BackupManagementType?.ToString(),
                properties?.ContainerId,
                properties?.HealthStatus);

            if (string.IsNullOrWhiteSpace(storageAccount)
                || string.Equals(info.FriendlyName, storageAccount, StringComparison.OrdinalIgnoreCase)
                || string.Equals(info.SourceResourceId, storageAccount, StringComparison.OrdinalIgnoreCase))
            {
                containers.Add(info);
            }
        }

        return containers;
    }

    private static string? GetProtectableContainerType(ProtectableContainer? container) => container switch
    {
        StorageProtectableContainer => "StorageContainer",
        VmAppContainerProtectableContainer => "VMAppContainer",
        null => null,
        _ => container.GetType().Name
    };

    public async Task RefreshContainersAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string backupManagementType,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        await StartRefreshContainersAsync(rgResource, vaultName, backupManagementType, cancellationToken);
    }

    private static async Task<Response> StartRefreshContainersAsync(
        ResourceGroupResource rgResource,
        string vaultName,
        string backupManagementType,
        CancellationToken cancellationToken)
    {
        var filter = backupManagementType switch
        {
            "AzureStorage" or "AzureIaasVM" or "AzureWorkload" => $"backupManagementType eq '{backupManagementType}'",
            _ => throw new ArgumentException("backupManagementType must be 'AzureStorage', 'AzureIaasVM', or 'AzureWorkload'.", nameof(backupManagementType))
        };

        var response = await rgResource.RefreshProtectionContainerAsync(
            vaultName,
            FabricName,
            filter: filter,
            cancellationToken: cancellationToken);

        if (response.Status != (int)HttpStatusCode.Accepted)
        {
            throw new RequestFailedException(response.Status, "The container discovery request was not accepted.");
        }

        return response;
    }

    internal const int RefreshPollMaxAttempts = 60;
    private static readonly TimeSpan s_refreshPollDefaultDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_refreshPollMaxDelay = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_refreshPollTimeout = TimeSpan.FromMinutes(10);

    private static TimeSpan GetRefreshPollDelay(Response response)
    {
        if (EnvironmentHelpers.IsPlaybackTesting())
        {
            return TimeSpan.Zero;
        }

        if (response.Headers.TryGetValue("Retry-After", out var retryAfter)
            && int.TryParse(retryAfter, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds))
        {
            var delay = TimeSpan.FromSeconds(seconds);
            return delay > s_refreshPollMaxDelay ? s_refreshPollMaxDelay : delay;
        }

        return s_refreshPollDefaultDelay;
    }

    /// <summary>
    /// Polls the refreshContainers operation result (Location header) until discovery finishes so
    /// that a subsequent container registration can see newly discovered VMs. Honors Retry-After
    /// within a bounded total wait.
    /// </summary>
    private async Task WaitForRefreshContainersAsync(Response refreshResponse, string? tenant, CancellationToken cancellationToken)
    {
        if (!refreshResponse.Headers.TryGetValue("Location", out var location) || string.IsNullOrEmpty(location))
        {
            return;
        }

        if (!Uri.TryCreate(location, UriKind.Absolute, out var operationUri) || operationUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException("The container discovery request returned an invalid operation location.");
        }

        // The service controls the Location header; authorize it against the configured cloud's ARM endpoint.
        AzureService.ValidateAzureServiceEndpoint(operationUri.AbsoluteUri, "arm");

        var pipeline = await CreateArmPipelineAsync(tenant, cancellationToken);
        var pollDelay = GetRefreshPollDelay(refreshResponse);
        var waited = TimeSpan.Zero;

        for (var attempt = 0; attempt < RefreshPollMaxAttempts && waited + pollDelay <= s_refreshPollTimeout; attempt++)
        {
            await Task.Delay(pollDelay, cancellationToken);
            waited += pollDelay;

            using var request = pipeline.CreateRequest();
            request.Method = RequestMethod.Get;
            request.Uri.Reset(operationUri);

            using var response = await pipeline.SendRequestAsync(request, cancellationToken);
            if (response.Status is (int)HttpStatusCode.OK or (int)HttpStatusCode.NoContent)
            {
                return;
            }

            if (response.Status != (int)HttpStatusCode.Accepted)
            {
                throw new RequestFailedException(response);
            }

            pollDelay = GetRefreshPollDelay(response);
        }

        throw new TimeoutException(
            "Container discovery did not complete in time. Run 'azurebackup container refresh --backup-management-type AzureWorkload' and retry the registration.");
    }

    public async Task<ContainerRegisterResult> RegisterContainerAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string? storageAccountId,
        string? vmId,
        string? workloadType,
        bool acquireLock,
        string? tenant,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(vmId))
        {
            return await RegisterWorkloadContainerAsync(vaultName, resourceGroup, subscription, vmId, workloadType, tenant, cancellationToken);
        }

        return await RegisterStorageContainerAsync(vaultName, resourceGroup, subscription, storageAccountId!, acquireLock, tenant, cancellationToken);
    }

    private async Task<ContainerRegisterResult> RegisterWorkloadContainerAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string vmId,
        string? workloadType,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(vmId), vmId));

        var profile = RsvDatasourceRegistry.ResolveForContainerRegistration(workloadType)
            ?? throw new ArgumentException(
                $"Workload type '{workloadType}' does not support VM container registration. " +
                $"Supported values: {string.Join(", ", RsvDatasourceRegistry.ContainerRegistrationTypeNames)}.",
                nameof(workloadType));

        ResourceIdentifier vmResourceId;
        try
        {
            vmResourceId = new ResourceIdentifier(vmId);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or UriFormatException)
        {
            throw new ArgumentException(
                $"Invalid VM ID '{vmId}'. Expected a VM name or a fully-qualified ARM resource ID " +
                "(e.g., /subscriptions/{sub}/resourceGroups/{rg}/providers/Microsoft.Compute/virtualMachines/{name}).", ex);
        }

        if (!string.Equals(vmResourceId.ResourceType.ToString(), "Microsoft.Compute/virtualMachines", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"Invalid VM ID '{vmId}'. Expected a resource of type 'Microsoft.Compute/virtualMachines'.", nameof(vmId));
        }

        if (!string.Equals(vmResourceId.SubscriptionId, subscription, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"VM '{vmResourceId.Name}' is in subscription '{vmResourceId.SubscriptionId}', but vault '{vaultName}' is in subscription '{subscription}'. " +
                "The VM and the Recovery Services vault must be in the same subscription.", nameof(vmId));
        }

        var vmName = vmResourceId.Name;
        var containerName = RsvNamingHelper.DeriveContainerName(vmResourceId.ToString(), profile.FriendlyName);
        var nextSteps =
            $"Run 'azurebackup protectableitem inquire --container \"{containerName}\"' to discover databases, " +
            $"then 'azurebackup protectableitem list --workload-type {profile.FriendlyName}' to list them.";

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var collection = rgResource.GetBackupProtectionContainers();

        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken: cancellationToken);
        var vaultLocation = vault.Value.Data.Location;

        try
        {
            var existing = await collection.GetAsync(vaultName, FabricName, containerName, cancellationToken);
            var existingProperties = existing.Value.Data.Properties;
            if (string.Equals(existingProperties?.RegistrationStatus, "Registered", StringComparison.OrdinalIgnoreCase))
            {
                // The container name has no subscription segment, so confirm it is bound to this exact VM.
                var existingSourceId = (existingProperties as WorkloadContainer)?.SourceResourceId?.ToString();
                if (!string.Equals(existingSourceId, vmResourceId.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        $"Vault '{vaultName}' already has container '{containerName}' registered for a different VM ('{existingSourceId ?? "unknown"}'). " +
                        "Verify --vm and --subscription.", nameof(vmId));
                }

                return new ContainerRegisterResult(
                    Status: "Succeeded",
                    Container: MapRegisteredContainer(containerName, existingProperties),
                    AlreadyRegistered: true,
                    Message: $"VM '{vmName}' is already registered with vault '{vaultName}'. {nextSteps}");
            }
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            // Container is not registered yet - continue with registration below.
        }

        var refreshResponse = await StartRefreshContainersAsync(rgResource, vaultName, BackupManagementType.AzureWorkload.ToString(), cancellationToken);
        await WaitForRefreshContainersAsync(refreshResponse, tenant, cancellationToken);

        var data = new BackupProtectionContainerData(vaultLocation)
        {
            Properties = new VmAppContainerProtectionContainer
            {
                BackupManagementType = BackupManagementType.AzureWorkload,
                FriendlyName = vmName,
                SourceResourceId = vmResourceId,
                WorkloadType = new BackupWorkloadType(profile.ApiWorkloadType!),
            }
        };

        var operation = await collection.CreateOrUpdateAsync(WaitUntil.Started, vaultName, FabricName, containerName, data, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        var registeredProperties = operation.Value.Data.Properties;
        return new ContainerRegisterResult(
            Status: registeredProperties?.RegistrationStatus ?? "Succeeded",
            Container: MapRegisteredContainer(containerName, registeredProperties),
            AlreadyRegistered: false,
            Message: $"VM '{vmName}' registered with vault '{vaultName}' for {profile.FriendlyName} workload backup. {nextSteps}");
    }

    private async Task<ContainerRegisterResult> RegisterStorageContainerAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string storageAccountId,
        bool acquireLock,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(storageAccountId), storageAccountId));

        ResourceIdentifier storageAccountResourceId;
        try
        {
            storageAccountResourceId = new ResourceIdentifier(storageAccountId);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or UriFormatException)
        {
            throw new ArgumentException(
                $"Invalid storage account ID '{storageAccountId}'. Expected a storage account name or a fully-qualified ARM resource ID " +
                "(e.g., /subscriptions/{sub}/resourceGroups/{rg}/providers/Microsoft.Storage/storageAccounts/{name}).", ex);
        }

        var storageAccountName = storageAccountResourceId.Name;
        var storageAccountResourceGroup = storageAccountResourceId.ResourceGroupName ?? resourceGroup;
        var containerName = $"StorageContainer;Storage;{storageAccountResourceGroup};{storageAccountName}";

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgId = ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup);
        var rgResource = armClient.GetResourceGroupResource(rgId);
        var collection = rgResource.GetBackupProtectionContainers();

        var vaultId = RecoveryServicesVaultResource.CreateResourceIdentifier(subscription, resourceGroup, vaultName);
        var vaultResource = armClient.GetRecoveryServicesVaultResource(vaultId);
        var vault = await vaultResource.GetAsync(cancellationToken: cancellationToken);
        var vaultLocation = vault.Value.Data.Location;

        // Idempotency pre-check: if the container is already registered, return early without
        // issuing another registration request.
        try
        {
            var existing = await collection.GetAsync(vaultName, FabricName, containerName, cancellationToken);
            var existingProperties = existing.Value.Data.Properties;
            if (string.Equals(existingProperties?.RegistrationStatus, "Registered", StringComparison.OrdinalIgnoreCase))
            {
                return new ContainerRegisterResult(
                    Status: "Succeeded",
                    Container: MapRegisteredContainer(containerName, existingProperties),
                    AlreadyRegistered: true,
                    Message: $"Storage account '{storageAccountName}' is already registered with vault '{vaultName}'. Run 'azurebackup protectableitem inquire' to (re)discover file shares.");
            }
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            // Container is not registered yet - continue with registration below.
        }

        var data = new BackupProtectionContainerData(vaultLocation)
        {
            Properties = new StorageContainer
            {
                BackupManagementType = BackupManagementType.AzureStorage,
                FriendlyName = storageAccountName,
                SourceResourceId = storageAccountResourceId,
                AcquireStorageAccountLock = acquireLock ? AcquireStorageAccountLock.Acquire : AcquireStorageAccountLock.NotAcquire,
            }
        };

        var operation = await collection.CreateOrUpdateAsync(WaitUntil.Started, vaultName, FabricName, containerName, data, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        var registeredProperties = operation.Value.Data.Properties;
        return new ContainerRegisterResult(
            Status: registeredProperties?.RegistrationStatus ?? "Succeeded",
            Container: MapRegisteredContainer(containerName, registeredProperties),
            AlreadyRegistered: false,
            Message: $"Storage account '{storageAccountName}' registered with vault '{vaultName}'. Run 'azurebackup protectableitem inquire' to discover file shares, then 'azurebackup protecteditem protect' to enable backup.");
    }

    public async Task<InquireResult> InquireContainerAsync(
        string vaultName,
        string resourceGroup,
        string subscription,
        string containerName,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters(
            (nameof(vaultName), vaultName),
            (nameof(resourceGroup), resourceGroup),
            (nameof(subscription), subscription),
            (nameof(containerName), containerName));

        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var containerId = BackupProtectionContainerResource.CreateResourceIdentifier(
            subscription, resourceGroup, vaultName, FabricName, containerName);
        var containerResource = armClient.GetBackupProtectionContainerResource(containerId);

        try
        {
            await containerResource.InquireAsync(filter: null, cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            throw new KeyNotFoundException(
                $"Protection container '{containerName}' was not found in vault '{vaultName}'. " +
                "Register the storage account first with 'azurebackup container register'.");
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
        {
            return new InquireResult(
                Status: "Accepted",
                Container: containerName,
                Message: "An inquiry is already in progress for this container. Poll 'azurebackup protectableitem list' to see discovered file shares.");
        }

        return new InquireResult(
            Status: "Accepted",
            Container: containerName,
            Message: "Container inquiry accepted. The vault will asynchronously enumerate backup-able file shares. Poll 'azurebackup protectableitem list' to see discovered items.");
    }

    private static RegisteredContainerInfo MapRegisteredContainer(string name, BackupGenericProtectionContainer? properties) =>
        new(
            Name: name,
            FriendlyName: properties?.FriendlyName,
            BackupManagementType: properties?.BackupManagementType?.ToString(),
            RegistrationStatus: properties?.RegistrationStatus,
            HealthStatus: properties?.HealthStatus,
            SourceResourceId: properties switch
            {
                StorageContainer storage => storage.SourceResourceId?.ToString(),
                WorkloadContainer workload => workload.SourceResourceId?.ToString(),
                _ => null
            });

    /// <summary>
    /// Normalizes user-provided workload type values to the API filter format.
    /// The REST API filter expects specific types like "SAPHanaDatabase" but users
    /// commonly pass "SAPHana" (which is what the API returns in workloadType fields).
    /// Validates input against known workload types to prevent OData injection.
    /// </summary>
    private static string NormalizeWorkloadTypeForFilter(string workloadType)
    {
        var normalized = workloadType.ToUpperInvariant() switch
        {
            "SQL" or "SQLDATABASE" => "SQLDataBase",
            "SQLINSTANCE" => "SQLInstance",
            "SAPHANA" or "SAPHANADATABASE" => "SAPHanaDatabase",
            "SAPHANASYSTEM" => "SAPHanaSystem",
            "SAPHANADBINSTANCE" or "SAPHANADBI" => "SAPHanaDBInstance",
            "VM" or "IAASVM" or "VIRTUALMACHINE" => "VM",
            "FILESHARE" or "AZUREFILESHARE" or "AFS" => "AzureFileShare",
            "SAPASE" or "SAPASEDATABASE" or "ASE" or "SYBASE" => "SAPAseDatabase",
            _ => (string?)null
        };

        if (normalized is null)
        {
            throw new ArgumentException(
                $"Unknown workload type '{workloadType}'. Supported values: SQL (or SQLDatabase), SQLInstance, SAPHana (or SAPHanaDatabase), SAPHanaSystem, SAPHanaDBInstance (or SAPHanaDBI), VM (or IaaSVM, VirtualMachine), FileShare (or AzureFileShare, AFS), SAPAse (or SAPAseDatabase, ASE, Sybase).");
        }

        return normalized;
    }

    private static ProtectableItemInfo MapToProtectableItemInfo(WorkloadProtectableItemResource data)
    {
        string? protectableItemType = null;
        string? workloadType = null;
        string? friendlyName = null;
        string? serverName = null;
        string? parentName = null;
        string? protectionState = null;
        string? containerName = null;

        if (data.Properties is WorkloadProtectableItem workloadItem)
        {
            protectableItemType = workloadItem switch
            {
                VmWorkloadSqlDatabaseProtectableItem => "SQLDataBase",
                VmWorkloadSapHanaDatabaseProtectableItem => "SAPHanaDatabase",
                VmWorkloadSqlInstanceProtectableItem => "SQLInstance",
                VmWorkloadSapHanaSystemProtectableItem => "SAPHanaSystem",
                FileShareProtectableItem => "AzureFileShare",
                _ => workloadItem.GetType().Name
            };
            workloadType = workloadItem.WorkloadType;
            friendlyName = workloadItem.FriendlyName;
            protectionState = workloadItem.ProtectionState?.ToString();

            if (workloadItem is VmWorkloadSqlDatabaseProtectableItem sqlDb)
            {
                serverName = sqlDb.ServerName;
                parentName = sqlDb.ParentName;
            }
            else if (workloadItem is VmWorkloadSapHanaDatabaseProtectableItem hanaDb)
            {
                serverName = hanaDb.ServerName;
                parentName = hanaDb.ParentName;
            }
            else if (workloadItem is FileShareProtectableItem fileShare)
            {
                parentName = fileShare.ParentContainerFriendlyName;
                containerName = fileShare.ParentContainerFabricId;
            }
        }

        return new ProtectableItemInfo(
            data.Id?.ToString(),
            data.Name,
            protectableItemType,
            workloadType,
            friendlyName,
            serverName,
            parentName,
            protectionState,
            containerName);
    }
}

internal static class RsvNamingHelper
{
    public static string DeriveContainerName(string datasourceId, string? datasourceType = null)
    {
        var profile = RsvDatasourceRegistry.Resolve(datasourceType);
        if (profile?.IsWorkloadType == true)
        {
            var resourceId = new ResourceIdentifier(datasourceId);
            return $"{profile.ContainerNamePrefix};{resourceId.ResourceGroupName};{resourceId.Name}";
        }

        var vmResourceId = new ResourceIdentifier(datasourceId);

        if (profile?.ProtectedItemType == RsvProtectedItemType.AzureFileShare)
        {
            return $"StorageContainer;Storage;{vmResourceId.ResourceGroupName};{ExtractStorageAccountName(vmResourceId)}";
        }

        var resourceType = vmResourceId.ResourceType.Type;

        return resourceType.ToLowerInvariant() switch
        {
            "virtualmachines" => $"IaasVMContainer;iaasvmcontainerv2;{vmResourceId.ResourceGroupName};{vmResourceId.Name}",
            "storageaccounts" => $"StorageContainer;Storage;{vmResourceId.ResourceGroupName};{vmResourceId.Name}",
            _ => $"GenericContainer;{vmResourceId.ResourceGroupName};{vmResourceId.Name}"
        };
    }

    public static string DeriveProtectedItemName(string datasourceId, string? datasourceType = null)
    {
        var profile = RsvDatasourceRegistry.Resolve(datasourceType);
        if (profile?.IsWorkloadType == true)
        {
            return datasourceId;
        }

        var resourceId = new ResourceIdentifier(datasourceId);

        if (profile?.ProtectedItemType == RsvProtectedItemType.AzureFileShare)
        {
            return $"AzureFileShare;{resourceId.Name}";
        }

        var resourceType = resourceId.ResourceType.Type;

        return resourceType.ToLowerInvariant() switch
        {
            "virtualmachines" => $"VM;iaasvmcontainerv2;{resourceId.ResourceGroupName};{resourceId.Name}",
            "storageaccounts" => $"AzureFileShare;{resourceId.Name}",
            _ => $"GenericProtectedItem;{resourceId.ResourceGroupName};{resourceId.Name}"
        };
    }

    private static string ExtractStorageAccountName(ResourceIdentifier resourceId)
    {
        ResourceIdentifier? current = resourceId;
        while (current is not null)
        {
            if (string.Equals(current.ResourceType.Type, "storageAccounts", StringComparison.OrdinalIgnoreCase))
            {
                return current.Name;
            }

            current = current.Parent;
        }

        return resourceId.Name;
    }

    public static string GetStorageAccountId(ResourceIdentifier resourceId)
    {
        ResourceIdentifier? current = resourceId;
        while (current is not null)
        {
            if (string.Equals(current.ResourceType.Type, "storageAccounts", StringComparison.OrdinalIgnoreCase))
            {
                return current.ToString();
            }

            current = current.Parent;
        }

        return resourceId.ToString();
    }
}
