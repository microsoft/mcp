// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.ActivityLog;

/// <summary>
/// Activity log list API response model.
/// https://learn.microsoft.com/en-us/rest/api/monitor/activity-logs/list#response
/// </summary>
public sealed class ActivityLogListResponse
{
    public string? NextLink { get; set; }

    public ActivityLogEventData[] Value { get; set; } = [];
}
