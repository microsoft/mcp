// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Data.Tables;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Services.Models;
using Azure.ResourceManager;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Services.Host;

namespace Azure.Mcp.Tools.Storage.Services;

public sealed class StorageService(IAzureService azureService, IFileSystem fileSystem)
    : BaseAzureResourceService(azureService), IStorageService
{
    private const int BlobPageSize = 100;
    private const int ContainerPageSize = 100;
    private const int TablePageSize = 100;

    private static readonly HashSet<string> s_validSkus = new(StringComparer.OrdinalIgnoreCase)
    {
        "Standard_LRS", "Standard_GRS", "Standard_RAGRS", "Standard_ZRS", "Premium_LRS", "Premium_ZRS",
        "Standard_GZRS", "Standard_RAGZRS"
    };

    private static readonly HashSet<string> s_validTiers = new(StringComparer.OrdinalIgnoreCase) { "hot", "cool", "premium", "cold" };

    public async Task<ResourceQueryResults<StorageAccountInfo>> GetAccountDetails(
        string? account,
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        var accounts = new List<StorageAccountInfo>();

        if (string.IsNullOrEmpty(account))
        {
            // List all accounts
            return await ExecuteResourceQueryAsync(
                "Microsoft.Storage/storageAccounts",
                resourceGroup,
                subscription,
                ConvertToAccountInfoModel,
                tenant: tenant,
                cancellationToken: cancellationToken);
        }
        else
        {
            var storageAccount = await ExecuteSingleResourceQueryAsync(
                "Microsoft.Storage/storageAccounts",
                resourceGroup,
                subscription,
                ConvertToAccountInfoModel,
                additionalFilter: $"name =~ '{EscapeKqlString(account)}'",
                tenant: tenant,
                cancellationToken: cancellationToken) ?? throw new KeyNotFoundException($"Storage account '{account}' not found in subscription '{subscription}'.");

            return new([storageAccount], false);
        }
    }

    public async Task<StorageAccountResult> CreateStorageAccount(
        string account,
        string resourceGroup,
        string location,
        string subscription,
        string? sku = null,
        string? accessTier = null,
        bool? enableHierarchicalNamespace = null,
        string? tenant = null,
        bool allowSharedKeyAccess = false,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(account), account),
            (nameof(resourceGroup), resourceGroup),
            (nameof(location), location),
            (nameof(subscription), subscription));

        // Fail fast on invalid account names (3-24 lowercase letters/numbers) instead of relying on the
        // ARM service to reject the request, which surfaces a less specific error.
        ValidateStorageAccountName(account);

        // Create ArmClient for deployments
        ArmClient armClient = await CreateArmClientWithApiVersionAsync(
            "Microsoft.Storage/storageAccounts",
            "2024-01-01",
            tenant: tenant,
            cancellationToken: cancellationToken);

        // Resolve subscription display name to GUID (consistent with all other storage operations).
        // Skip resolution when subscription is already a GUID to avoid an unnecessary round-trip.
        var subscriptionId = AzureService.IsSubscriptionId(subscription)
            ? subscription
            : (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        // Prepare data
        ResourceIdentifier accountId = new($"/subscriptions/{subscriptionId}/resourceGroups/{resourceGroup}/providers/Microsoft.Storage/storageAccounts/{account}");
        var createContent = new StorageAccountCreateOrUpdateContent
        {
            Sku = new()
            {
                Name = string.IsNullOrEmpty(sku) ? "Standard_LRS" : ParseStorageSkuName(sku),
                Tier = "Standard"
            },
            Kind = "StorageV2",
            Location = location,
            Properties = new()
            {
                AccessTier = string.IsNullOrEmpty(accessTier) ? "Hot" : ParseAccessTier(accessTier),
                EnableHttpsTrafficOnly = true,
                AllowBlobPublicAccess = false,
                AllowSharedKeyAccess = allowSharedKeyAccess,
                IsHnsEnabled = enableHierarchicalNamespace ?? false,
                MinimumTlsVersion = "TLS1_2"
            }
        };

        var result = await CreateOrUpdateGenericResourceAsync(
            armClient,
            accountId,
            location,
            createContent,
            StorageJsonContext.Default.StorageAccountCreateOrUpdateContent,
            cancellationToken);
        if (!result.HasData)
        {
            return new(
                HasData: false,
                Id: null,
                Name: null,
                Type: null,
                Location: null,
                SkuName: null,
                SkuTier: null,
                Kind: null,
                Properties: null);
        }
        else
        {
            return new(
                HasData: true,
                Id: result.Data.Id.ToString(),
                Name: result.Data.Name,
                Type: result.Data.ResourceType.ToString(),
                Location: result.Data.Location,
                SkuName: result.Data.Sku?.Name,
                SkuTier: result.Data.Sku?.Tier,
                Kind: result.Data.Kind,
                Properties: result.Data.Properties?.ToObjectFromJson(StorageJsonContext.Default.IDictionaryStringObject));
        }
    }

    public async Task<(List<Storage.Models.BlobInfo> Blobs, string? NextCursor)> GetBlobDetails(
        string account,
        string container,
        string? blob,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(account), account),
            (nameof(container), container));

        if (!string.IsNullOrEmpty(blob) && cursor is not null)
        {
            throw new ArgumentException("A cursor cannot be used with a specific blob.", nameof(cursor));
        }

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var containerClient = blobServiceClient.GetBlobContainerClient(container);

        var blobInfos = new List<Storage.Models.BlobInfo>();
        if (string.IsNullOrEmpty(blob))
        {
            await foreach (var page in containerClient.GetBlobsAsync(new()
            {
                Prefix = prefix,
                Traits = BlobTraits.Metadata
            }, cancellationToken: cancellationToken).AsPages(cursor, BlobPageSize).WithCancellation(cancellationToken))
            {
                foreach (var blobItem in page.Values)
                {
                    blobInfos.Add(ToBlobInfo(blobItem));
                }

                return (blobInfos, string.IsNullOrEmpty(page.ContinuationToken) ? null : page.ContinuationToken);
            }
        }
        else
        {
            var blobClient = containerClient.GetBlobClient(blob);

            var response = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);
            var properties = response.Value;
            blobInfos.Add(new(
                blob,
                properties.LastModified,
                properties.ETag.ToString(),
                properties.ContentLength,
                properties.ContentType,
                properties.ContentHash,
                properties.BlobType.ToString(),
                properties.Metadata,
                properties.LeaseStatus.ToString(),
                properties.LeaseState.ToString(),
                properties.LeaseDuration.ToString(),
                properties.CopyStatus.ToString(),
                properties.CopySource,
                properties.CopyCompletedOn,
                properties.AccessTier.ToString(),
                properties.AccessTierChangedOn,
                properties.HasLegalHold,
                properties.CreatedOn,
                properties.ArchiveStatus,
                properties.VersionId));
        }

        return (blobInfos, null);
    }

    public async Task<BlobListResult> ListBlobs(
        string account,
        string container,
        string delimiter,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(account), account),
            (nameof(container), container));
        ArgumentException.ThrowIfNullOrEmpty(delimiter);

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var containerClient = blobServiceClient.GetBlobContainerClient(container);

        await foreach (var page in containerClient.GetBlobsByHierarchyAsync(new GetBlobsByHierarchyOptions
        {
            Prefix = prefix,
            Delimiter = delimiter,
            Traits = BlobTraits.Metadata
        }, cancellationToken).AsPages(cursor, BlobPageSize).WithCancellation(cancellationToken))
        {
            var blobs = new List<Storage.Models.BlobInfo>();
            var prefixes = new List<string>();
            foreach (var item in page.Values)
            {
                if (item.IsPrefix)
                {
                    prefixes.Add(item.Prefix);
                }
                else
                {
                    blobs.Add(ToBlobInfo(item.Blob));
                }
            }

            return new(blobs, prefixes, string.IsNullOrEmpty(page.ContinuationToken) ? null : page.ContinuationToken);
        }

        return new([], [], null);
    }

    private static Storage.Models.BlobInfo ToBlobInfo(BlobItem blobItem) => new(
        blobItem.Name,
        blobItem.Properties.LastModified,
        blobItem.Properties.ETag?.ToString(),
        blobItem.Properties.ContentLength,
        blobItem.Properties.ContentType,
        blobItem.Properties.ContentHash,
        blobItem.Properties.BlobType?.ToString(),
        blobItem.Metadata,
        blobItem.Properties.LeaseStatus?.ToString(),
        blobItem.Properties.LeaseState?.ToString(),
        blobItem.Properties.LeaseDuration?.ToString(),
        blobItem.Properties.CopyStatus?.ToString(),
        blobItem.Properties.CopySource,
        blobItem.Properties.CopyCompletedOn,
        blobItem.Properties.AccessTier?.ToString(),
        blobItem.Properties.AccessTierChangedOn,
        blobItem.Properties.HasLegalHold,
        blobItem.Properties.CreatedOn,
        blobItem.Properties.ArchiveStatus?.ToString(),
        blobItem.VersionId);

    public async Task<(List<ContainerInfo> Containers, string? NextCursor)> GetContainerDetails(
        string account,
        string? container,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(account), account));

        if (!string.IsNullOrEmpty(container) && cursor is not null)
        {
            throw new ArgumentException("A cursor cannot be used with a specific container.", nameof(cursor));
        }

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var containers = new List<ContainerInfo>();

        if (string.IsNullOrEmpty(container))
        {
            await foreach (var page in blobServiceClient.GetBlobContainersAsync(prefix: prefix, cancellationToken: cancellationToken)
                .AsPages(cursor, ContainerPageSize).WithCancellation(cancellationToken))
            {
                foreach (var containerItem in page.Values)
                {
                    var properties = containerItem.Properties;
                    containers.Add(new(
                    containerItem.Name,
                    properties.LastModified,
                    properties.ETag.ToString(),
                    properties.Metadata,
                    properties.LeaseStatus?.ToString(),
                    properties.LeaseState?.ToString(),
                    properties.LeaseDuration?.ToString(),
                    properties.PublicAccess?.ToString(),
                    properties.HasImmutabilityPolicy,
                    properties.HasLegalHold,
                    properties.DeletedOn,
                    properties.RemainingRetentionDays,
                        properties.HasImmutableStorageWithVersioning));
                }

                return (containers, string.IsNullOrEmpty(page.ContinuationToken) ? null : page.ContinuationToken);
            }
        }
        else
        {
            var containerClient = blobServiceClient.GetBlobContainerClient(container);

            var response = await containerClient.GetPropertiesAsync(cancellationToken: cancellationToken);
            var properties = response.Value;
            containers.Add(new(
                container,
                properties.LastModified,
                properties.ETag.ToString(),
                properties.Metadata,
                properties.LeaseStatus?.ToString(),
                properties.LeaseState?.ToString(),
                properties.LeaseDuration?.ToString(),
                properties.PublicAccess?.ToString(),
                properties.HasImmutabilityPolicy,
                properties.HasLegalHold,
                properties.DeletedOn,
                properties.RemainingRetentionDays,
                properties.HasImmutableStorageWithVersioning));
        }

        return (containers, null);
    }

    public async Task<ContainerInfo> CreateContainer(
        string account,
        string container,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(account), account),
            (nameof(container), container));

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var containerClient = blobServiceClient.GetBlobContainerClient(container);

        await containerClient.CreateAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        var response = await containerClient.GetPropertiesAsync(cancellationToken: cancellationToken);
        var properties = response.Value;
        return new(
            container,
            properties.LastModified,
            properties.ETag.ToString(),
            properties.Metadata,
            properties.LeaseStatus?.ToString(),
            properties.LeaseState?.ToString(),
            properties.LeaseDuration?.ToString(),
            properties.PublicAccess?.ToString(),
            properties.HasImmutabilityPolicy,
            properties.HasLegalHold,
            properties.DeletedOn,
            properties.RemainingRetentionDays,
            properties.HasImmutableStorageWithVersioning);
    }

    private async Task<BlobServiceClient> CreateBlobServiceClient(
        string account,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        Uri uri = ValidateBlobEndpoint(AzureService,
            new Uri(GetBlobEndpoint(account)));
        var options = AddDefaultPolicies(new BlobClientOptions());
        options.Transport = new HttpClientTransport(AzureService.GetClient());
        return new BlobServiceClient(uri, await GetCredential(tenant, cancellationToken), options);
    }

    private static string ParseStorageSkuName(string sku)
    {
        if (string.IsNullOrEmpty(sku))
        {
            throw new ArgumentException("Storage SKU cannot be null or empty.");
        }

        if (!s_validSkus.Contains(sku))
        {
            throw new ArgumentException($"Invalid storage SKU '{sku}'. Valid values are: {string.Join(", ", s_validSkus)}.");
        }

        return sku;
    }

    private static string ParseAccessTier(string accessTier)
    {
        if (!s_validTiers.Contains(accessTier))
        {
            throw new ArgumentException($"Invalid access tier '{accessTier}'. Valid values are: {string.Join(", ", s_validTiers)}.");
        }

        return accessTier;
    }

    public async Task<BlobUploadResult> UploadBlob(
        string account,
        string container,
        string blob,
        string localFilePath,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(account), account),
            (nameof(container), container),
            (nameof(blob), blob),
            (nameof(localFilePath), localFilePath));

        if (!fileSystem.FileExists(localFilePath))
        {
            throw new FileNotFoundException($"Local file not found: {localFilePath}");
        }

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var blobContainerClient = blobServiceClient.GetBlobContainerClient(container);
        var blobClient = blobContainerClient.GetBlobClient(blob);

        // Upload the file
        using var fileStream = fileSystem.OpenRead(localFilePath);
        var response = await blobClient.UploadAsync(fileStream, false, cancellationToken);

        return new(
            Blob: blob,
            Container: container,
            UploadedFile: localFilePath,
            LastModified: response.Value.LastModified,
            ETag: response.Value.ETag.ToString(),
            MD5Hash: response.Value.ContentHash != null ? Convert.ToBase64String(response.Value.ContentHash) : null
        );
    }

    private static StorageAccountInfo ConvertToAccountInfoModel(JsonElement item)
    {
        StorageAccountData? storageAccount = StorageAccountData.FromJson(item)
            ?? throw new InvalidOperationException("Failed to parse storage account data");

        return new(
            Name: storageAccount.ResourceName ?? "Unknown",
            Location: storageAccount.Location,
            Kind: storageAccount.Kind,
            SkuName: storageAccount.Sku?.Name,
            SkuTier: storageAccount.Sku?.Tier,
            IsHnsEnabled: storageAccount.Properties?.IsHnsEnabled,
            ProvisioningState: storageAccount.Properties?.StorageAccountProvisioningState,
            CreatedOn: storageAccount.Properties?.CreatedOn,
            AllowBlobPublicAccess: storageAccount.Properties?.AllowBlobPublicAccess,
            EnableHttpsTrafficOnly: storageAccount.Properties?.EnableHttpsTrafficOnly,
            PublicNetworkAccess: storageAccount.Properties?.PublicNetworkAccess,
            NetworkAcls: storageAccount.Properties?.NetworkAcls);
    }

    private async Task<TableServiceClient> CreateTableServiceClient(
        string account,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        var options = AddDefaultPolicies(new TableClientOptions());
        options.Transport = new HttpClientTransport(AzureService.GetClient());
        Uri defaultUri = ValidateTableEndpoint(AzureService,
            new Uri(GetTableEndpoint(account)));
        return new TableServiceClient(defaultUri, await GetCredential(tenant, cancellationToken), options);
    }

    public async Task<(List<string> Tables, string? NextCursor)> ListTables(
        string account,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(account), account));

        var tables = new List<string>();

        var tableServiceClient = await CreateTableServiceClient(
            account,
            tenant,
            cancellationToken);

        await foreach (var page in tableServiceClient.QueryAsync(maxPerPage: TablePageSize, cancellationToken: cancellationToken)
            .AsPages(cursor, TablePageSize).WithCancellation(cancellationToken))
        {
            // Table Storage can return a continuation on an empty page. Return it instead of
            // fetching ahead so the caller controls when to continue.
            tables.AddRange(page.Values.Select(table => table.Name));
            return (tables, string.IsNullOrEmpty(page.ContinuationToken) ? null : page.ContinuationToken);
        }
        return (tables, null);
    }

    internal static void ValidateStorageAccountName(string account)
    {
        if (string.IsNullOrWhiteSpace(account))
        {
            throw new ArgumentException("Storage account name cannot be null or empty.", nameof(account));
        }

        if (account.Length < 3 || account.Length > 24)
        {
            throw new ArgumentException(
                $"Storage account name must be between 3 and 24 characters. Got: {account.Length}.", nameof(account));
        }

        foreach (var c in account)
        {
            if (!char.IsAsciiLetter(c) && !char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c))
            {
                throw new ArgumentException(
                    $"Storage account name contains invalid character '{c}'. Only lowercase ASCII letters and numbers are allowed.", nameof(account));
            }
        }
    }

    private string GetBlobEndpoint(string account)
    {
        account = account.ToLowerInvariant();
        ValidateStorageAccountName(account);
        // These suffixes must stay in sync with the "storage-blob" allow-list in
        // EndpointValidator.AllowLists.cs; otherwise ValidateBlobEndpoint rejects the constructed endpoint.
        return AzureService.CloudConfiguration.CloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud => $"https://{account}.blob.core.windows.net",
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud => $"https://{account}.blob.core.chinacloudapi.cn",
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud => $"https://{account}.blob.core.usgovcloudapi.net",
            _ => throw new ArgumentException(
                $"The configured Azure cloud is not supported for Azure Storage endpoints. Value given: '{AzureService.CloudConfiguration.CloudType}'.",
                nameof(AzureService.CloudConfiguration.CloudType))
        };
    }

    private string GetTableEndpoint(string account)
    {
        account = account.ToLowerInvariant();
        ValidateStorageAccountName(account);
        // These suffixes must stay in sync with the "storage-table" allow-list in
        // EndpointValidator.AllowLists.cs; otherwise ValidateTableEndpoint rejects the constructed endpoint.
        return AzureService.CloudConfiguration.CloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud => $"https://{account}.table.core.windows.net",
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud => $"https://{account}.table.core.chinacloudapi.cn",
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud => $"https://{account}.table.core.usgovcloudapi.net",
            _ => throw new ArgumentException(
                $"The configured Azure cloud is not supported for Azure Storage endpoints. Value given: '{AzureService.CloudConfiguration.CloudType}'.",
                nameof(AzureService.CloudConfiguration.CloudType))
        };
    }

    /// <summary>
    /// Validates that the given Azure Storage blob endpoint satisfies the expected Azure service endpoint pattern.
    /// </summary>
    /// <param name="endpoint">The URI of the blob service endpoint to validate.</param>
    /// <returns>The validated URI of the blob service endpoint.</returns>
    internal static Uri ValidateBlobEndpoint(IAzureService azureService, Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        azureService.ValidateAzureServiceEndpoint(
            endpoint: endpoint.AbsoluteUri,
            serviceType: "storage-blob");
        return endpoint;
    }

    /// <summary>
    /// Validates that the given Azure Storage table endpoint satisfies the expected Azure service endpoint pattern.
    /// </summary>
    /// <param name="endpoint">The URI of the table service endpoint to validate.</param>
    /// <returns>The validated URI of the table service endpoint.</returns>
    internal static Uri ValidateTableEndpoint(IAzureService azureService, Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        azureService.ValidateAzureServiceEndpoint(
            endpoint: endpoint.AbsoluteUri,
            serviceType: "storage-table");
        return endpoint;
    }
}
