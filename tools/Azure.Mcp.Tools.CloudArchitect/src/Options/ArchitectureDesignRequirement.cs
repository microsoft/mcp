// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.CloudArchitect.Options;

/// <summary>
/// Represents a single architecture design requirement.
/// </summary>
public class ArchitectureDesignRequirement
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Category { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Description { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Source { get; set; } = string.Empty;

    public RequirementImportance Importance { get; set; }

    public double Confidence { get; set; }
}
