// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmPowerStateResult(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property: JsonPropertyName("resourceGroup"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string ResourceGroup,
    [property: JsonPropertyName("powerAction"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string PowerAction,
    [property: JsonPropertyName("message"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Message,
    [property: JsonPropertyName("completed"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool Completed,
    [property: JsonPropertyName("statusUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StatusUri = null);
