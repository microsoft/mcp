// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.CloudArchitect.Options;

/// <summary>
/// The state object for the architecture design tool.
/// </summary>
public class ArchitectureDesignToolState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string> ArchitectureComponents { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ArchitectureDesignTiers ArchitectureTiers { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Thought { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string SuggestedHint { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ArchitectureDesignRequirements Requirements { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ArchitectureDesignConfidenceFactors ConfidenceFactors { get; set; } = new();
}
