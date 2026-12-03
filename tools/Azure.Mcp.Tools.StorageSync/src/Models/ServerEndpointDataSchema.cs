// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Server Endpoint information.
/// </summary>
public sealed record ServerEndpointDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("serverResourceId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerResourceId = null,
    [property: JsonPropertyName("serverLocalPath"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerLocalPath = null,
    [property: JsonPropertyName("serverName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerName = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonPropertyName("lastOperationName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null,
    [property: JsonPropertyName("lastWorkflowId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonPropertyName("friendlyName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FriendlyName = null,
    [property: JsonPropertyName("syncStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncStatusSchema? SyncStatus = null,
    [property: JsonPropertyName("cloudTiering"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointCloudTieringSchema? CloudTiering = null,
    [property: JsonPropertyName("offlineDataTransfer"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointOfflineDataTransferSchema? OfflineDataTransfer = null,
    [property: JsonPropertyName("syncPolicies"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncPoliciesSchema? SyncPolicies = null,
    [property: JsonPropertyName("recallStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointRecallStatusSchema? RecallStatus = null)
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
    [property: JsonPropertyName("status"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status = null,
    [property: JsonPropertyName("downloadHealth"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DownloadHealth = null,
    [property: JsonPropertyName("uploadHealth"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UploadHealth = null,
    [property: JsonPropertyName("combinedHealth"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? CombinedHealth = null,
    [property: JsonPropertyName("syncActivity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SyncActivity = null,
    [property: JsonPropertyName("totalPersistentFilesNotSyncingCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalPersistentFilesNotSyncingCount = null,
    [property: JsonPropertyName("lastUpdatedOn"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastUpdatedOn = null,
    [property: JsonPropertyName("uploadActivity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncActivityStatusSchema? UploadActivity = null,
    [property: JsonPropertyName("downloadActivity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] ServerEndpointSyncActivityStatusSchema? DownloadActivity = null)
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
            ServerEndpointSyncActivityStatusSchema.FromSdkObject(sdkStatus.DownloadActivity)
        );
    }
};

/// <summary>
/// Cloud tiering configuration for a server endpoint.
/// </summary>
public sealed record ServerEndpointCloudTieringSchema(
    [property: JsonPropertyName("enabled"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Enabled = null,
    [property: JsonPropertyName("volumeFreeSpacePercent"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? VolumeFreeSpacePercent = null,
    [property: JsonPropertyName("tierFilesOlderThanDays"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? TierFilesOlderThanDays = null)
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
    [property: JsonPropertyName("enabled"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Enabled = null,
    [property: JsonPropertyName("shareName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ShareName = null)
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
    [property: JsonPropertyName("initialDownloadPolicy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InitialDownloadPolicy = null,
    [property: JsonPropertyName("initialUploadPolicy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InitialUploadPolicy = null,
    [property: JsonPropertyName("localCacheMode"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LocalCacheMode = null)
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
    [property: JsonPropertyName("status"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status = null,
    [property: JsonPropertyName("lastUpdatedOn"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastUpdatedOn = null,
    [property: JsonPropertyName("totalRecallErrorsCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalRecallErrorsCount = null,
    [property: JsonPropertyName("recallErrors"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<ServerEndpointRecallErrorSchema>? RecallErrors = null)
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
    [property: JsonPropertyName("errorCode"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? ErrorCode = null,
    [property: JsonPropertyName("count"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Count = null)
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
