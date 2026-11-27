// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Shapes the items of a build into its result at the output level asked for. No I/O.</summary>
internal static class HealthModelBuildResults
{
    /// <summary>
    /// The result of a build, from one item per object. The counts cover every object. With no <paramref name="output"/> asked for,
    /// a build that wrote lists only what went wrong, and one that did not lists the plan. Unless the output is Full, objects
    /// with the same outcome share one item.
    /// </summary>
    internal static HealthModelBuildResult Shape(
        string id,
        HealthModelBuildMode mode,
        HealthModelBuildOutcome outcome,
        string planId,
        IReadOnlyList<HealthModelBuildItem> items,
        HealthModelBuildOutput? output)
    {
        var counts = items
            .GroupBy(item => item.Action)
            .OrderBy(action => action.Key)
            .ToDictionary(action => action.Key.ToString(), action => action.GroupBy(item => item.Kind).ToDictionary(kind => kind.Key, kind => kind.Sum(item => item.Names.Count)));
        var wrote = outcome is HealthModelBuildOutcome.Applied or HealthModelBuildOutcome.PartiallyApplied;
        var listed = (output ?? (wrote ? HealthModelBuildOutput.ErrorsOnly : HealthModelBuildOutput.Compact)) switch
        {
            HealthModelBuildOutput.Full => items,
            HealthModelBuildOutput.Compact => Merge(items.Where(item => item.Action != HealthModelBuildAction.Unchanged)),
            HealthModelBuildOutput.ErrorsOnly => Merge(items.Where(item => item.Action is HealthModelBuildAction.Blocked or HealthModelBuildAction.Failed or HealthModelBuildAction.Skipped)),
            _ => [],
        };
        return new(id, mode, outcome, planId, counts, [.. listed]);
    }

    private static IEnumerable<HealthModelBuildItem> Merge(IEnumerable<HealthModelBuildItem> items) =>
        items
            .Select(item => item with { Resource = null })
            .GroupBy(item => string.Join(
                '\u001f',
                item.Kind,
                item.Action,
                item.Risk,
                item.Error,
                string.Join(';', (item.Changes ?? []).Select(change => $"{change.Path}={change.Before?.GetRawText()}>{change.After?.GetRawText()}"))))
            .Select(group => group.First() with { Names = [.. group.SelectMany(item => item.Names)] });
}
