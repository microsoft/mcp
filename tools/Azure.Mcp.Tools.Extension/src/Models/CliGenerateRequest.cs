// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Extension.Models;

// Null-valued properties are written to preserve the external request contract.
public sealed record AzureCliGenerateRequest(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Question,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] AzureCliCopilotHistory[] History,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [property: JsonPropertyName("enable_parameter_injection")] bool? EnableParameterInjection);

public sealed record AzureCliCopilotHistory(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Content,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Role);
