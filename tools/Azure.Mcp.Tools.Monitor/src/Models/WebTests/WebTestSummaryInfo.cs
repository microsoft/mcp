// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.WebTests;

public class WebTestSummaryInfo
{
    [JsonPropertyName("resourceName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string ResourceName { get; set; }

    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Location { get; set; }

    [JsonPropertyName("resourceGroup")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroup { get; set; }

    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; set; }

    [JsonPropertyName("appInsightsComponentId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AppInsightsComponentId { get; set; }
}
