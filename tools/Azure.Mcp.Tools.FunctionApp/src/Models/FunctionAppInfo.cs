// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FunctionApp.Models;

public record FunctionAppInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("name")] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("resourceGroupName")] string? ResourceGroupName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("location")] string? Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("appServicePlanName")] string? AppServicePlanName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("status")] string? Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("defaultHostName")] string? DefaultHostName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonPropertyName("tags")] IDictionary<string, string>? Tags
);
