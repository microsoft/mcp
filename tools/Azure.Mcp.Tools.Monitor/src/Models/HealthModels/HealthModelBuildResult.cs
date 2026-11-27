// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>The outcome of one build: how many objects each action covers, and the items that matter.</summary>
public sealed record HealthModelBuildResult(
    [property: Description("The health model's resource ID.")]
    string Id,
    HealthModelBuildMode Mode,
    [property: Description("How the build ended. Only Applied and PartiallyApplied wrote anything.")]
    HealthModelBuildOutcome Outcome,
    [property: Description("Identifies the plan: the changes and the live values they replace. Pass it as --expected-plan to apply exactly this plan.")]
    string PlanId,
    [property: Description("How many objects each action covers, by action and then by manifest section, such as Create.entities.")]
    Dictionary<string, Dictionary<string, int>> Counts,
    [property: Description("The objects the output level lists; see --output.")]
    List<HealthModelBuildItem> Items);
