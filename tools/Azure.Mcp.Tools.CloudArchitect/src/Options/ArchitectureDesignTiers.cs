// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.CloudArchitect.Options;

/// <summary>
/// Represents the different architecture tiers.
/// </summary>
public class ArchitectureDesignTiers
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Infrastructure { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Platform { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Application { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Data { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Security { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> Operations { get; set; } = new();
}
