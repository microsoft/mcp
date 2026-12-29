// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.ActivityLog;

/// <summary>
/// Activity log event data model.
/// https://learn.microsoft.com/en-us/rest/api/monitor/activity-logs/list#eventdata
/// </summary>
public sealed class ActivityLogEventData
{
    public required string Description { get; set; }

    public required string ResourceId { get; set; }

    public required ActivityLogLocalizableString OperationName { get; set; }

    public required ActivityLogEventLevel Level { get; set; }

    public required string EventTimestamp { get; set; }

    public required Dictionary<string, object> Properties { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Caller { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CorrelationId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? Category { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OperationId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroupName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? ResourceProviderName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? Status { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? SubStatus { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SubscriptionId { get; set; }
}
