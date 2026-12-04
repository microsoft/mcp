// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// Settings for the optional agent that edits source code inside the loop. Off by default.
/// </summary>
public sealed class ImprovementAgentSettings
{
    public bool Enabled { get; set; }

    public string? Model { get; set; }
}
