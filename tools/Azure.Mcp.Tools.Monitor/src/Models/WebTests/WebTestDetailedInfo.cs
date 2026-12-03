// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.ApplicationInsights.Models;

namespace Azure.Mcp.Tools.Monitor.Models.WebTests;

public class WebTestDetailedInfo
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

    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; set; }

    [JsonPropertyName("webTestName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WebTestName { get; set; }

    [JsonPropertyName("isEnabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IsEnabled { get; set; }

    [JsonPropertyName("syntheticMonitorId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SyntheticMonitorId { get; set; }

    [JsonPropertyName("frequencyInSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? FrequencyInSeconds { get; set; } = 300; // Default to 5 minutes

    [JsonPropertyName("timeoutInSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? TimeoutInSeconds { get; set; } = 30; // Default to 30 seconds

    [JsonPropertyName("isRetryEnabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IsRetryEnabled { get; set; } = false; // Default to disabled

    [JsonPropertyName("locations")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? Locations { get; set; }

    [JsonPropertyName("request")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(LegacyWebTestJsonConverter<WebTestRequest>))]
    public WebTestRequest? Request { get; set; }

    [JsonPropertyName("validationRules")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(LegacyWebTestJsonConverter<WebTestValidationRules>))]
    public WebTestValidationRules? ValidationRules { get; set; }

    [JsonPropertyName("appInsightsComponentId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AppInsightsComponentId { get; set; }
}
