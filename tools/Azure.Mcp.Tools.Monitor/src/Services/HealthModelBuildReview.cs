// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Decides which changes someone must have seen before they are made. A change above Low risk is applied only with the plan
/// ID of a preview, so what is written is what was reviewed. No I/O.
/// </summary>
internal static class HealthModelBuildReview
{
    /// <summary>
    /// What a wrong change of this kind would cost. <paramref name="changes"/> holds the values an Update changes and is
    /// empty for a Create or a Delete. High is what takes something away that an entity's health rests on: an object other
    /// than a relationship, or a signal of an entity. A new object, a new value of a field, and a relationship added or
    /// removed lose nothing that the next build cannot put back.
    /// </summary>
    internal static HealthModelBuildRisk RiskOf(HealthModelKind kind, HealthModelBuildAction action, IReadOnlyList<HealthModelBuildChange> changes) =>
        (kind, action) switch
        {
            (HealthModelKind.Relationships, _) => HealthModelBuildRisk.Low,
            (_, HealthModelBuildAction.Delete) => HealthModelBuildRisk.High,
            (_, HealthModelBuildAction.Update) when RemovesFromSignals(changes) => HealthModelBuildRisk.High,
            _ => HealthModelBuildRisk.Low,
        };

    /// <summary>
    /// Whether an update takes a signal, a signal group, or a value inside one away: a path under signalGroups or
    /// signalAggregationGroups, which feeds the entity's health too, that has no new value.
    /// </summary>
    internal static bool RemovesFromSignals(IReadOnlyList<HealthModelBuildChange> changes) =>
        changes.Any(change => change.After is null
            && (change.Path.Contains("signalGroups", StringComparison.Ordinal) || change.Path.Contains("signalAggregationGroups", StringComparison.Ordinal)));

    /// <summary>Why an apply of <paramref name="plan"/> must not run with the plan ID it was given, or null when it may.</summary>
    internal static HealthModelBuildOutcome? Stops(HealthModelBuildPlan plan, string? expectedPlan)
    {
        if (string.IsNullOrWhiteSpace(expectedPlan))
        {
            return plan.Steps.Any(step => step.Executes && step.Risk > HealthModelBuildRisk.Low) ? HealthModelBuildOutcome.PlanRequired : null;
        }

        return string.Equals(expectedPlan.Trim(), plan.PlanId, StringComparison.OrdinalIgnoreCase) ? null : HealthModelBuildOutcome.PlanChanged;
    }
}
