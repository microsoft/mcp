// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// Reduced projection of an Azure Monitor Health Model.
/// </summary>
public class HealthModelSummary
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroup { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningState { get; set; }
}
