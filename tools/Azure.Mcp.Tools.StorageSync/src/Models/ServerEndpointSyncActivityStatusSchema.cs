// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync.Models;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Upload or download activity details for a server endpoint sync session.
/// </summary>
public sealed record ServerEndpointSyncActivityStatusSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? Timestamp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? PerItemErrorCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? AppliedItemCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalItemCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? AppliedBytes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalBytes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SyncMode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? SessionMinutesRemaining = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingFileCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingDirectoryCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingDeleteCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingLogicalSizeBytes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsRemainingFinal = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? RecentItemsPerSecond = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? RecentMegabytesPerSecond = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InProgressLargeFilePath = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? InProgressLargeFileSizeBytes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? InProgressLargeFilePercentComplete = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Warning = null)
{
    public static ServerEndpointSyncActivityStatusSchema? FromSdkObject(ServerEndpointSyncActivityStatus? activity)
    {
        if (activity == null)
        {
            return null;
        }

        return new(
            activity.Timestamp,
            activity.PerItemErrorCount,
            activity.AppliedItemCount,
            activity.TotalItemCount,
            activity.AppliedBytes,
            activity.TotalBytes,
            activity.SyncMode?.ToString(),
            activity.SessionMinutesRemaining,
            activity.RemainingFileCount,
            activity.RemainingDirectoryCount,
            activity.RemainingDeleteCount,
            activity.RemainingLogicalSizeBytes,
            activity.IsRemainingFinal,
            activity.RecentItemsPerSecond,
            activity.RecentMegabytesPerSecond,
            activity.InProgressLargeFilePath,
            activity.InProgressLargeFileSizeBytes,
            activity.InProgressLargeFilePercentComplete,
            activity.Warning?.ToString());
    }
}
