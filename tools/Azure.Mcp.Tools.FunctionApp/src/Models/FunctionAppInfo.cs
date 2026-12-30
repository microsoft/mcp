// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FunctionApp.Models;

public record FunctionAppInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroupName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? AppServicePlanName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DefaultHostName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IDictionary<string, string>? Tags,
    string? Kind = null,
    string? VirtualNetworkSubnetId = null,
    bool? VnetRouteAllEnabled = null,
    FunctionAppFlexConsumptionInfo? FlexConsumption = null
);
