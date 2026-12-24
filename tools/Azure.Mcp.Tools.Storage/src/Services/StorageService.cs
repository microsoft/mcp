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

namespace Azure.Mcp.Tools.Storage.Services;

public sealed class StorageService(IAzureService azureService)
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

        if (!File.Exists(localFilePath))
        {
            throw new FileNotFoundException($"Local file not found: {localFilePath}");
        }

        var blobServiceClient = await CreateBlobServiceClient(account, tenant, cancellationToken);
        var blobContainerClient = blobServiceClient.GetBlobContainerClient(container);
        var blobClient = blobContainerClient.GetBlobClient(blob);

        // Upload the file
        using var fileStream = File.OpenRead(localFilePath);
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

    public async Task<TableEntityQueryResult> QueryTableEntities(
        string account,
        string table,
        string? filter = null,
        string[]? select = null,
        int top = 100,
        string? continuationToken = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateStorageAccountName(account);
        ValidateTableEntityQuery(table, filter, select, top, continuationToken);
        var serviceClient = await CreateTableServiceClient(account, tenant, cancellationToken);
        return await QueryTableEntitiesPageAsync(serviceClient.GetTableClient(table), filter, select, top, continuationToken, cancellationToken);
    }

    internal static async Task<TableEntityQueryResult> QueryTableEntitiesPageAsync(
        TableClient client, string? filter, string[]? select, int top, string? continuationToken, CancellationToken cancellationToken)
    {
        // Return exactly one service page; do not drain the query or discard an empty page's token.
        await foreach (var page in client.QueryAsync<TableEntity>(filter: filter, maxPerPage: top, select: select,
            cancellationToken: cancellationToken).AsPages(continuationToken, top).WithCancellation(cancellationToken))
        {
            return new(page.Values.Select(ConvertTableEntity).ToList(), page.ContinuationToken);
        }
        return new([], null);
    }

    internal static JsonElement ConvertTableEntity(TableEntity entity)
    {
        // Explicitly write all EDM property types without reflection-based serialization (Native AOT).
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in entity)
            {
                writer.WritePropertyName(name);
                switch (value)
                {
                    case null:
                        writer.WriteNullValue();
                        break;
                    case string text:
                        writer.WriteStringValue(text);
                        break;
                    case bool boolean:
                        writer.WriteBooleanValue(boolean);
                        break;
                    case int number:
                        writer.WriteNumberValue(number);
                        break;
                    case long number:
                        writer.WriteNumberValue(number);
                        break;
                    case double number when double.IsFinite(number):
                        writer.WriteNumberValue(number);
                        break;
                    case double number:
                        writer.WriteStringValue(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        break;
                    case Guid guid:
                        writer.WriteStringValue(guid);
                        break;
                    case DateTimeOffset timestamp:
                        writer.WriteStringValue(timestamp);
                        break;
                    case DateTime timestamp:
                        writer.WriteStringValue(timestamp);
                        break;
                    case byte[] bytes:
                        writer.WriteBase64StringValue(bytes);
                        break;
                    case BinaryData bytes:
                        writer.WriteBase64StringValue(bytes.ToMemory().Span);
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported Azure Table entity property type.");
                }
            }
            writer.WriteEndObject();
        }
        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    internal static void ValidateTableEntityQuery(string table, string? filter, string[]? select, int top, string? continuationToken)
    {
        if (string.IsNullOrEmpty(table) || table.Length is < 3 or > 63 || !char.IsAsciiLetter(table[0]) ||
            table.Any(c => !char.IsAsciiLetterOrDigit(c)) || table.Equals("tables", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("--table must be 3 to 63 ASCII letters or digits, start with a letter, and not be the reserved name 'tables'.");
        }

        if (top is < 1 or > 1000)
        {
            throw new ArgumentException("--top must be between 1 and 1000.");
        }

        // The SDK encodes this as a single read-only $filter value, not a URL or executable statement.
        // Leave OData syntax and the service's comparison limit to Azure rather than blocking valid literals.
        if (filter is not null && (string.IsNullOrWhiteSpace(filter) || filter.Length > 8192 || filter.Any(char.IsControl)))
        {
            throw new ArgumentException("--filter must be a nonempty OData expression of at most 8192 characters without control characters.");
        }

        if (select is not null && (select.Length is < 1 or > 255 ||
            select.Any(property => string.IsNullOrWhiteSpace(property) || property.Length > 255 ||
                !(char.IsLetter(property[0]) || property[0] == '_') ||
                property.Any(c => !(char.IsLetterOrDigit(c) || c == '_')))))
        {
            throw new ArgumentException("--select must contain 1 to 255 property names, each at most 255 characters, starting with a letter or underscore and containing only letters, digits, or underscores.");
        }

        if (continuationToken is not null && (string.IsNullOrWhiteSpace(continuationToken) || continuationToken.Length > 16384 || continuationToken.Any(char.IsControl)))
        {
            throw new ArgumentException("--continuation-token must be a nonempty token of at most 16384 characters without control characters.");
        }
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
