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
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Description { get; set; }

    [JsonPropertyName("resourceId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string ResourceId { get; set; }

    [JsonPropertyName("operationName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required ActivityLogLocalizableString OperationName { get; set; }

    [JsonPropertyName("level")]
    public required ActivityLogEventLevel Level { get; set; }

    [JsonPropertyName("eventTimestamp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string EventTimestamp { get; set; }

    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required Dictionary<string, object> Properties { get; set; }

    [JsonPropertyName("caller")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Caller { get; set; }

    [JsonPropertyName("correlationId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CorrelationId { get; set; }

    [JsonPropertyName("category")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? Category { get; set; }

    [JsonPropertyName("operationId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OperationId { get; set; }

    [JsonPropertyName("resourceGroupName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroupName { get; set; }

    [JsonPropertyName("resourceProviderName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? ResourceProviderName { get; set; }

    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? Status { get; set; }

    [JsonPropertyName("subStatus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActivityLogLocalizableString? SubStatus { get; set; }

    [JsonPropertyName("subscriptionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SubscriptionId { get; set; }
}
