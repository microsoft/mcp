// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildResultsTests
{
    private static readonly List<HealthModelBuildItem> s_items =
    [
        new("entities", HealthModelBuildAction.Create, ["a"]),
        new("entities", HealthModelBuildAction.Create, ["b"]),
        new("entities", HealthModelBuildAction.Unchanged, ["c"]),
        new("entities", HealthModelBuildAction.Failed, ["d"], Error: "Create failed: HTTP 500"),
        new("relationships", HealthModelBuildAction.Skipped, ["a-d"], Error: "entities/d failed, and this depends on it."),
    ];

    // The counts always cover every object. What is listed besides depends on the output level, and on whether anything was written.
    [Theory]
    [InlineData(HealthModelBuildOutput.Summary, HealthModelBuildOutcome.Previewed, "")]
    [InlineData(HealthModelBuildOutput.Compact, HealthModelBuildOutcome.Previewed, "Create:a+b,Failed:d,Skipped:a-d")]
    [InlineData(HealthModelBuildOutput.ErrorsOnly, HealthModelBuildOutcome.PartiallyApplied, "Failed:d,Skipped:a-d")]
    [InlineData(HealthModelBuildOutput.Full, HealthModelBuildOutcome.Previewed, "Create:a,Create:b,Unchanged:c,Failed:d,Skipped:a-d")]
    [InlineData(null, HealthModelBuildOutcome.Previewed, "Create:a+b,Failed:d,Skipped:a-d")]
    [InlineData(null, HealthModelBuildOutcome.PlanChanged, "Create:a+b,Failed:d,Skipped:a-d")]
    [InlineData(null, HealthModelBuildOutcome.PartiallyApplied, "Failed:d,Skipped:a-d")]
    public void Shape_ListsWhatTheOutputLevelAsksFor(HealthModelBuildOutput? output, HealthModelBuildOutcome outcome, string listed)
    {
        var result = HealthModelBuildResults.Shape(ModelId, HealthModelBuildMode.Apply, outcome, "0123456789abcdef", s_items, output);

        Assert.Equal(listed, string.Join(',', result.Items.Select(item => $"{item.Action}:{string.Join('+', item.Names)}")));
        Assert.Equal((2, 1, 1, 1), (result.Counts["Create"]["entities"], result.Counts["Unchanged"]["entities"], result.Counts["Failed"]["entities"], result.Counts["Skipped"]["relationships"]));
        Assert.Equal((ModelId, outcome, "0123456789abcdef"), (result.Id, result.Outcome, result.PlanId));
    }

    // A bulk update that makes the same change to eight entities is one item with eight names.
    [Fact]
    public void Shape_GroupsObjectsThatShareAnOutcome()
    {
        var manifest = """{"patches":[{"kind":"entities","names":[NAMES],"set":{"/properties/impact":"Limited"}}]}"""
            .Replace("NAMES", string.Join(',', CpuEntities.Select(suffix => $"\"{EntityName(suffix)}\"")));
        var plan = Plan(manifest, LiveModel());

        var result = HealthModelBuildResults.Shape(ModelId, HealthModelBuildMode.Preview, HealthModelBuildOutcome.Previewed, plan.PlanId, [.. plan.Steps.Select(step => step.ToItem(step.Body))], null);

        var updated = result.Items.Where(item => item.Action == HealthModelBuildAction.Update).ToList();
        Assert.Equal(CpuEntities.Count - 1, updated.Sum(item => item.Names.Count));
        Assert.Single(updated);
        Assert.Null(updated[0].Resource);
    }
}
