// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Kusto.Models;

public record KustoClusterModel(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string ClusterName,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("resourceGroup"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroupName,
    [property: JsonPropertyName("subscription"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SubscriptionId,
    [property: JsonPropertyName("sku"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Sku,
    [property: JsonPropertyName("zones"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Zones,
    [property: JsonPropertyName("identity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Identity,
    [property: JsonPropertyName("etag"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ETag,
    [property: JsonPropertyName("state"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? State,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("clusterUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClusterUri,
    [property: JsonPropertyName("dataIngestionUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DataIngestionUri,
    [property: JsonPropertyName("stateReason"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StateReason,
    [property: JsonPropertyName("isStreamingIngestEnabled"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsStreamingIngestEnabled,
    [property: JsonPropertyName("engineType"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EngineType,
    [property: JsonPropertyName("isAutoStopEnabled"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? IsAutoStopEnabled
);
