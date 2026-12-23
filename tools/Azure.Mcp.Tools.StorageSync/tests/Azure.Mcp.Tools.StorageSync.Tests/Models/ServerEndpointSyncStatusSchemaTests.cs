// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.StorageSync.Models;
using Azure.ResourceManager.StorageSync.Models;
using Xunit;

namespace Azure.Mcp.Tools.StorageSync.Tests.Models;

public class ServerEndpointSyncStatusSchemaTests
{
    // 0x80C83096 as returned by the service: a negative signed HRESULT.
    private const int SyncBlockedHResult = unchecked((int)0x80C83096);

    [Fact]
    public void FromSdkObject_MapsUploadAndDownloadSessionStatus()
    {
        var lastSync = new DateTimeOffset(2026, 12, 18, 22, 35, 0, TimeSpan.Zero);
        var lastSuccess = lastSync.AddHours(-1);
        var upload = ArmStorageSyncModelFactory.ServerEndpointSyncSessionStatus(
            lastSyncResult: SyncBlockedHResult,
            lastSyncTimestamp: lastSync,
            lastSyncSuccessTimestamp: lastSuccess,
            lastSyncPerItemErrorCount: 3,
            persistentFilesNotSyncingCount: 2,
            transientFilesNotSyncingCount: 1,
            filesNotSyncingErrors: [ArmStorageSyncModelFactory.ServerEndpointFilesNotSyncingError(errorCode: unchecked((int)0x80C8031D), persistentCount: 2, transientCount: 1)],
            lastSyncMode: ServerEndpointSyncMode.Regular);
        var download = ArmStorageSyncModelFactory.ServerEndpointSyncSessionStatus(lastSyncResult: 0);
        var status = ArmStorageSyncModelFactory.ServerEndpointSyncStatus(
            combinedHealth: ServerEndpointHealthState.Healthy,
            uploadStatus: upload,
            downloadStatus: download);

        var result = ServerEndpointSyncStatusSchema.FromSdkObject(status);

        Assert.NotNull(result);
        Assert.Equal("Healthy", result.CombinedHealth);

        var uploadResult = Assert.IsType<ServerEndpointSyncSessionStatusSchema>(result.UploadStatus);
        Assert.Equal(-2134364010, uploadResult.LastSyncResult);
        Assert.Equal("0x80C83096", uploadResult.LastSyncResultHex);
        Assert.Equal(lastSync, uploadResult.LastSyncTimestamp);
        Assert.Equal(lastSuccess, uploadResult.LastSyncSuccessTimestamp);
        Assert.Equal(3, uploadResult.LastSyncPerItemErrorCount);
        Assert.Equal(2, uploadResult.PersistentFilesNotSyncingCount);
        Assert.Equal(1, uploadResult.TransientFilesNotSyncingCount);
        Assert.Equal("Regular", uploadResult.LastSyncMode);
        var error = Assert.Single(uploadResult.FilesNotSyncingErrors!);
        Assert.Equal("0x80C8031D", error.ErrorCodeHex);
        Assert.Equal(2, error.PersistentCount);
        Assert.Equal(1, error.TransientCount);

        var downloadResult = Assert.IsType<ServerEndpointSyncSessionStatusSchema>(result.DownloadStatus);
        Assert.Equal(0, downloadResult.LastSyncResult);
        Assert.Equal("0x00000000", downloadResult.LastSyncResultHex);
    }

    [Fact]
    public void FromSdkObject_LeavesSessionStatusNullWhenServiceOmitsIt()
    {
        var status = ArmStorageSyncModelFactory.ServerEndpointSyncStatus(combinedHealth: ServerEndpointHealthState.Healthy);

        var result = ServerEndpointSyncStatusSchema.FromSdkObject(status);

        Assert.NotNull(result);
        Assert.Null(result.UploadStatus);
        Assert.Null(result.DownloadStatus);
    }

    [Fact]
    public void Serialize_IncludesLastSyncResultHex()
    {
        var status = ArmStorageSyncModelFactory.ServerEndpointSyncStatus(
            uploadStatus: ArmStorageSyncModelFactory.ServerEndpointSyncSessionStatus(lastSyncResult: SyncBlockedHResult));

        var json = JsonSerializer.Serialize(ServerEndpointSyncStatusSchema.FromSdkObject(status), StorageSyncJsonContext.Default.ServerEndpointSyncStatusSchema);

        using var document = JsonDocument.Parse(json);
        var upload = document.RootElement.GetProperty("uploadStatus");
        Assert.Equal(-2134364010, upload.GetProperty("lastSyncResult").GetInt32());
        Assert.Equal("0x80C83096", upload.GetProperty("lastSyncResultHex").GetString());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("downloadStatus").ValueKind);
    }
}
