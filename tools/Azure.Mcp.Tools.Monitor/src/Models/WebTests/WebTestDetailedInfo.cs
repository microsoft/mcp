// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.ApplicationInsights.Models;

namespace Azure.Mcp.Tools.Monitor.Models.WebTests;

public class WebTestDetailedInfo
{
    public required string ResourceName { get; set; }

    public required string Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroup { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WebTestName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IsEnabled { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SyntheticMonitorId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? FrequencyInSeconds { get; set; } = 300; // Default to 5 minutes

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? TimeoutInSeconds { get; set; } = 30; // Default to 30 seconds

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IsRetryEnabled { get; set; } = false; // Default to disabled

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IList<string>? Locations { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(LegacyWebTestJsonConverter<WebTestRequest>))]
    public WebTestRequest? Request { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(LegacyWebTestJsonConverter<WebTestValidationRules>))]
    public WebTestValidationRules? ValidationRules { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AppInsightsComponentId { get; set; }
}
