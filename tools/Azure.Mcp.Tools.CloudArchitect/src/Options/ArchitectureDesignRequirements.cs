// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.CloudArchitect.Options;

/// <summary>
/// Contains all requirements for the architecture design.
/// </summary>
public class ArchitectureDesignRequirements
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<ArchitectureDesignRequirement> Explicit { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<ArchitectureDesignRequirement> Implicit { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<ArchitectureDesignRequirement> Assumed { get; set; } = new();
}
