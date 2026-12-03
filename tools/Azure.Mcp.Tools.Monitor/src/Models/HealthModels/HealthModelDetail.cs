// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// Azure Monitor Health Model with its identity and tags and a health state.
/// <see cref="HealthState"/> is null when the root entity's health cannot be retrieved.
/// </summary>
public sealed class HealthModelDetail : HealthModelSummary
{
    [JsonPropertyName("healthState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? HealthState { get; set; }

    [JsonPropertyName("identity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public HealthModelIdentity? Identity { get; set; }

    [JsonPropertyName("tags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? Tags { get; set; }
}
