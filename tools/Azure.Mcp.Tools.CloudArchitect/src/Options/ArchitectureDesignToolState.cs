// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.CloudArchitect.Options;

/// <summary>
/// The state object for the architecture design tool.
/// </summary>
public class ArchitectureDesignToolState
{
    public List<string> ArchitectureComponents { get; set; } = new();

    public ArchitectureDesignTiers ArchitectureTiers { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Thought { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SuggestedHint { get; set; } = string.Empty;

    public ArchitectureDesignRequirements Requirements { get; set; } = new();

    public ArchitectureDesignConfidenceFactors ConfidenceFactors { get; set; } = new();
}
