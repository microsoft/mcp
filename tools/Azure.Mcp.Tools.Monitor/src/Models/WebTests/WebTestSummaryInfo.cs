// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.WebTests;

public class WebTestSummaryInfo
{
    public required string ResourceName { get; set; }

    public required string Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroup { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AppInsightsComponentId { get; set; }
}
