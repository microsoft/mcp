// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync.Models;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Count of files not syncing for one per-item error code in the last sync session.
/// </summary>
public sealed record ServerEndpointFilesNotSyncingErrorSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ErrorCode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ErrorCodeHex = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? PersistentCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TransientCount = null)
{
    public static ServerEndpointFilesNotSyncingErrorSchema FromSdkObject(ServerEndpointFilesNotSyncingError error) =>
        new(error.ErrorCode, HResultFormatter.ToHex(error.ErrorCode), error.PersistentCount, error.TransientCount);
}
