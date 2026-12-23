// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Server Endpoint information.
/// </summary>
public sealed record ServerEndpointDataSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerResourceId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerLocalPath = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FriendlyName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncStatusSchema? SyncStatus = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointCloudTieringSchema? CloudTiering = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointOfflineDataTransferSchema? OfflineDataTransfer = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncPoliciesSchema? SyncPolicies = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointRecallStatusSchema? RecallStatus = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public ServerEndpointDataSchema() : this(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a ServerEndpointDataSchema from a StorageSyncServerEndpointResource.
    /// </summary>
    public static ServerEndpointDataSchema FromResource(StorageSyncServerEndpointResource resource)
    {
        var data = resource.Data;
        return new ServerEndpointDataSchema(
            data.Id.ToString(),
            data.Name,
            data.ResourceType.ToString(),
            data.ServerResourceId?.ToString(),
            data.ServerLocalPath,
            data.ServerName,
            data.ProvisioningState,
            data.LastOperationName,
            data.LastWorkflowId,
            data.FriendlyName,
            ServerEndpointSyncStatusSchema.FromSdkObject(data.SyncStatus),
            ServerEndpointCloudTieringSchema.FromSdkData(data.CloudTiering, data.VolumeFreeSpacePercent, data.TierFilesOlderThanDays),
            ServerEndpointOfflineDataTransferSchema.FromSdkData(data.OfflineDataTransfer, data.OfflineDataTransferShareName),
            ServerEndpointSyncPoliciesSchema.FromSdkData(data.InitialDownloadPolicy, data.InitialUploadPolicy, data.LocalCacheMode),
            ServerEndpointRecallStatusSchema.FromSdkObject(data.RecallStatus)
        );
    }
}

/// <summary>
/// Sync status information for a server endpoint.
/// </summary>
public sealed record ServerEndpointSyncStatusSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DownloadHealth = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UploadHealth = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? CombinedHealth = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SyncActivity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalPersistentFilesNotSyncingCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastUpdatedOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncActivityStatusSchema? UploadActivity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncActivityStatusSchema? DownloadActivity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncSessionStatusSchema? UploadStatus = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncSessionStatusSchema? DownloadStatus = null)
{
    public static ServerEndpointSyncStatusSchema? FromSdkObject(Azure.ResourceManager.StorageSync.Models.ServerEndpointSyncStatus? sdkStatus)
    {
        if (sdkStatus == null)
            return null;

        return new ServerEndpointSyncStatusSchema(
            null,
            sdkStatus.DownloadHealth?.ToString(),
            sdkStatus.UploadHealth?.ToString(),
            sdkStatus.CombinedHealth?.ToString(),
            sdkStatus.SyncActivity?.ToString(),
            sdkStatus.TotalPersistentFilesNotSyncingCount,
            sdkStatus.LastUpdatedOn,
            ServerEndpointSyncActivityStatusSchema.FromSdkObject(sdkStatus.UploadActivity),
            ServerEndpointSyncActivityStatusSchema.FromSdkObject(sdkStatus.DownloadActivity),
            ServerEndpointSyncSessionStatusSchema.FromSdkObject(sdkStatus.UploadStatus),
            ServerEndpointSyncSessionStatusSchema.FromSdkObject(sdkStatus.DownloadStatus)
        );
    }
};

/// <summary>
/// Cloud tiering configuration for a server endpoint.
/// </summary>
public sealed record ServerEndpointCloudTieringSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Enabled = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? VolumeFreeSpacePercent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? TierFilesOlderThanDays = null)
{
    public static ServerEndpointCloudTieringSchema? FromSdkData(Azure.ResourceManager.StorageSync.Models.StorageSyncFeatureStatus? cloudTiering, int? volumeFreeSpacePercent, int? tierFilesOlderThanDays)
    {
        if (cloudTiering == null && volumeFreeSpacePercent == null && tierFilesOlderThanDays == null)
            return null;

        return new ServerEndpointCloudTieringSchema(
            cloudTiering?.ToString(),
            volumeFreeSpacePercent,
            tierFilesOlderThanDays
        );
    }
};

/// <summary>
/// Offline data transfer configuration for a server endpoint.
/// </summary>
public sealed record ServerEndpointOfflineDataTransferSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Enabled = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ShareName = null)
{
    public static ServerEndpointOfflineDataTransferSchema? FromSdkData(Azure.ResourceManager.StorageSync.Models.StorageSyncFeatureStatus? offlineDataTransfer, string? shareName)
    {
        if (offlineDataTransfer == null && shareName == null)
            return null;

        return new ServerEndpointOfflineDataTransferSchema(
            offlineDataTransfer?.ToString(),
            shareName
        );
    }
};

/// <summary>
/// Sync policies configuration for a server endpoint.
/// </summary>
public sealed record ServerEndpointSyncPoliciesSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InitialDownloadPolicy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InitialUploadPolicy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LocalCacheMode = null)
{
    public static ServerEndpointSyncPoliciesSchema? FromSdkData(Azure.ResourceManager.StorageSync.Models.InitialDownloadPolicy? initialDownloadPolicy, Azure.ResourceManager.StorageSync.Models.InitialUploadPolicy? initialUploadPolicy, Azure.ResourceManager.StorageSync.Models.LocalCacheMode? localCacheMode)
    {
        if (initialDownloadPolicy == null && initialUploadPolicy == null && localCacheMode == null)
            return null;

        return new ServerEndpointSyncPoliciesSchema(
            initialDownloadPolicy?.ToString(),
            initialUploadPolicy?.ToString(),
            localCacheMode?.ToString()
        );
    }
};

/// <summary>
/// Recall status information for a server endpoint.
/// </summary>
public sealed record ServerEndpointRecallStatusSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastUpdatedOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalRecallErrorsCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<ServerEndpointRecallErrorSchema>? RecallErrors = null)
{
    public static ServerEndpointRecallStatusSchema? FromSdkObject(Azure.ResourceManager.StorageSync.Models.ServerEndpointRecallStatus? sdkStatus)
    {
        if (sdkStatus == null)
            return null;

        return new ServerEndpointRecallStatusSchema(
            null,
            sdkStatus.LastUpdatedOn,
            sdkStatus.TotalRecallErrorsCount,
            sdkStatus.RecallErrors?.Select(ServerEndpointRecallErrorSchema.FromSdkObject).OfType<ServerEndpointRecallErrorSchema>().ToList() ?? []
        );
    }
};

/// <summary>
/// Recall error information for a server endpoint.
/// </summary>
public sealed record ServerEndpointRecallErrorSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? ErrorCode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Count = null)
{
    public static ServerEndpointRecallErrorSchema? FromSdkObject(Azure.ResourceManager.StorageSync.Models.ServerEndpointRecallError? sdkError)
    {
        if (sdkError == null)
            return null;

        return new ServerEndpointRecallErrorSchema(
            sdkError.ErrorCode,
            sdkError.Count
        );
    }
};
