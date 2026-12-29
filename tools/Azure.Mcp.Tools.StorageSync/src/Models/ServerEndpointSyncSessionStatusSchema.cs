// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync.Models;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Result of the last upload or download sync session for a server endpoint.
/// </summary>
public sealed record ServerEndpointSyncSessionStatusSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? LastSyncResult = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastSyncResultHex = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastSyncTimestamp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastSyncSuccessTimestamp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? LastSyncPerItemErrorCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? PersistentFilesNotSyncingCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TransientFilesNotSyncingCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<ServerEndpointFilesNotSyncingErrorSchema>? FilesNotSyncingErrors = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastSyncMode = null)
{
    public static ServerEndpointSyncSessionStatusSchema? FromSdkObject(ServerEndpointSyncSessionStatus? status)
    {
        if (status == null)
        {
            return null;
        }

        return new(
            status.LastSyncResult,
            HResultFormatter.ToHex(status.LastSyncResult),
            status.LastSyncTimestamp,
            status.LastSyncSuccessTimestamp,
            status.LastSyncPerItemErrorCount,
            status.PersistentFilesNotSyncingCount,
            status.TransientFilesNotSyncingCount,
            status.FilesNotSyncingErrors?.Select(ServerEndpointFilesNotSyncingErrorSchema.FromSdkObject).ToList(),
            status.LastSyncMode?.ToString());
    }
}
