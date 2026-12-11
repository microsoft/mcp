// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Storage.Models;

namespace Azure.Mcp.Tools.Storage.Services;

public interface IStorageService
{
    Task<ResourceQueryResults<StorageAccountInfo>> GetAccountDetails(
        string? account,
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<StorageAccountResult> CreateStorageAccount(
        string account,
        string resourceGroup,
        string location,
        string subscription,
        string? sku = null,
        string? accessTier = null,
        bool? enableHierarchicalNamespace = null,
        string? tenant = null,
        bool allowSharedKeyAccess = false,
        CancellationToken cancellationToken = default);

    Task<(List<BlobInfo> Blobs, string? NextCursor)> GetBlobDetails(
        string account,
        string container,
        string? blob,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<BlobListResult> ListBlobs(
        string account,
        string container,
        string delimiter,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<(List<ContainerInfo> Containers, string? NextCursor)> GetContainerDetails(
        string account,
        string? container,
        string? prefix = null,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<ContainerInfo> CreateContainer(
        string account,
        string container,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<BlobUploadResult> UploadBlob(
        string account,
        string container,
        string blob,
        string localFilePath,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<(List<string> Tables, string? NextCursor)> ListTables(
        string account,
        string? cursor = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);

    Task<TableEntityQueryResult> QueryTableEntities(
       string account,
       string table,
       string? filter = null,
       string[]? select = null,
       int top = 100,
       string? continuationToken = null,
       string? tenant = null,
       CancellationToken cancellationToken = default);
}
