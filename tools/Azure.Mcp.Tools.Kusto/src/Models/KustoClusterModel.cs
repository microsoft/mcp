// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Kusto.Models;

public record KustoClusterModel(
    [property: JsonPropertyName("name")] string ClusterName,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("resourceGroup"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroupName,
    [property: JsonPropertyName("subscription"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SubscriptionId,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Sku,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Zones,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Identity,
    [property: JsonPropertyName("etag"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ETag,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? State,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClusterUri,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DataIngestionUri,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StateReason,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsStreamingIngestEnabled,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EngineType,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsAutoStopEnabled
);
