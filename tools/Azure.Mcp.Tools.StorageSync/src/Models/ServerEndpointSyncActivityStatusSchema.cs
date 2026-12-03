// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync.Models;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Upload or download activity details for a server endpoint sync session.
/// </summary>
public sealed record ServerEndpointSyncActivityStatusSchema(
    [property: JsonPropertyName("timestamp"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? Timestamp = null,
    [property: JsonPropertyName("perItemErrorCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? PerItemErrorCount = null,
    [property: JsonPropertyName("appliedItemCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? AppliedItemCount = null,
    [property: JsonPropertyName("totalItemCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalItemCount = null,
    [property: JsonPropertyName("appliedBytes"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? AppliedBytes = null,
    [property: JsonPropertyName("totalBytes"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? TotalBytes = null,
    [property: JsonPropertyName("syncMode"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SyncMode = null,
    [property: JsonPropertyName("sessionMinutesRemaining"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? SessionMinutesRemaining = null,
    [property: JsonPropertyName("remainingFileCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingFileCount = null,
    [property: JsonPropertyName("remainingDirectoryCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingDirectoryCount = null,
    [property: JsonPropertyName("remainingDeleteCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingDeleteCount = null,
    [property: JsonPropertyName("remainingLogicalSizeBytes"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? RemainingLogicalSizeBytes = null,
    [property: JsonPropertyName("isRemainingFinal"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsRemainingFinal = null,
    [property: JsonPropertyName("recentItemsPerSecond"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? RecentItemsPerSecond = null,
    [property: JsonPropertyName("recentMegabytesPerSecond"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? RecentMegabytesPerSecond = null,
    [property: JsonPropertyName("inProgressLargeFilePath"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InProgressLargeFilePath = null,
    [property: JsonPropertyName("inProgressLargeFileSizeBytes"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? InProgressLargeFileSizeBytes = null,
    [property: JsonPropertyName("inProgressLargeFilePercentComplete"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? InProgressLargeFilePercentComplete = null,
    [property: JsonPropertyName("warning"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Warning = null)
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
