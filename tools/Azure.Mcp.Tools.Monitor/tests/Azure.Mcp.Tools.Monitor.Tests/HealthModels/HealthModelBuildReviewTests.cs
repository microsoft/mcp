// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildReviewTests
{
    // The rule as its owner stated it: changing relationships is always low risk; the risk is with entities and their signals.
    [Theory]
    [InlineData("Relationships", HealthModelBuildAction.Create, null, HealthModelBuildRisk.Low)]
    [InlineData("Relationships", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.Low)]
    [InlineData("Entities", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.High)]
    [InlineData("Entities", HealthModelBuildAction.Update, "properties.signalGroups.azureResource.signals[cpu]", HealthModelBuildRisk.High)]
    [InlineData("Entities", HealthModelBuildAction.Update, "properties.signalGroups.azureResource", HealthModelBuildRisk.High)]
    [InlineData("Entities", HealthModelBuildAction.Update, "properties.signalAggregationGroups[g1]", HealthModelBuildRisk.High)]
    [InlineData("Entities", HealthModelBuildAction.Update, "properties.signalAggregationGroups[g1].members", HealthModelBuildRisk.High)]
    [InlineData("Entities", HealthModelBuildAction.Create, null, HealthModelBuildRisk.Low)]
    [InlineData("HealthModel", HealthModelBuildAction.Create, null, HealthModelBuildRisk.Low)]
    [InlineData("HealthModel", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.High)]
    [InlineData("AuthenticationSettings", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.High)]
    [InlineData("SignalDefinitions", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.High)]
    [InlineData("DiscoveryRules", HealthModelBuildAction.Delete, null, HealthModelBuildRisk.High)]
    [InlineData("Relationships", HealthModelBuildAction.Update, "properties.labels", HealthModelBuildRisk.Low)]
    public void RiskOf_FollowsTheStatedRule(string kind, HealthModelBuildAction action, string? removed, HealthModelBuildRisk expected)
    {
        using var document = JsonDocument.Parse("""{"name":"cpu"}""");
        List<HealthModelBuildChange> changes = removed is null ? [] : [new(removed, document.RootElement.Clone(), null)];

        Assert.Equal(expected, HealthModelBuildReview.RiskOf(Enum.Parse<HealthModelKind>(kind), action, changes));
    }

    // An update that gives fields new values loses nothing that the next update cannot put back, so it is low risk: a position,
    // a display name, a threshold, one or many at once.
    [Theory]
    [InlineData("Entities", "properties.canvasPosition.x;properties.canvasPosition.y")]
    [InlineData("Entities", "properties.displayName")]
    [InlineData("Entities", "properties.signalGroups.azureResource.signals[cpu].evaluationRules.unhealthyRule.threshold")]
    [InlineData("Entities", "properties.canvasPosition.x;properties.signalGroups.dependencies.aggregationType")]
    [InlineData("HealthModel", "tags.env")]
    public void RiskOf_RatesAnUpdateOfFieldValuesLow(string kind, string paths)
    {
        using var document = JsonDocument.Parse("[40, 100]");
        List<HealthModelBuildChange> changes = [.. paths.Split(';').Select(path => new HealthModelBuildChange(path, document.RootElement[0].Clone(), document.RootElement[1].Clone()))];

        Assert.Equal(HealthModelBuildRisk.Low, HealthModelBuildReview.RiskOf(Enum.Parse<HealthModelKind>(kind), HealthModelBuildAction.Update, changes));
    }

    // An apply runs without a plan ID only when nothing in the plan is above Low risk. With one, it runs only when the ID is the plan's.
    [Theory]
    [InlineData(HealthModelBuildRisk.Low, null, null)]
    [InlineData(HealthModelBuildRisk.Low, " ", null)]
    [InlineData(HealthModelBuildRisk.High, null, HealthModelBuildOutcome.PlanRequired)]
    [InlineData(HealthModelBuildRisk.High, "ABCDEF0123456789", null)]
    [InlineData(HealthModelBuildRisk.High, "0000000000000000", HealthModelBuildOutcome.PlanChanged)]
    [InlineData(HealthModelBuildRisk.Low, "0000000000000000", HealthModelBuildOutcome.PlanChanged)]
    public void Stops_AnApplyThatWasNotReviewed(HealthModelBuildRisk risk, string? expectedPlan, HealthModelBuildOutcome? stops)
    {
        var plan = new HealthModelBuildPlan(
            [new(HealthModelKind.Entities, "api", HealthModelBuildAction.Update, Risk: risk), new(HealthModelKind.Entities, "web", HealthModelBuildAction.Unchanged, Risk: HealthModelBuildRisk.High)],
            "abcdef0123456789");

        Assert.Equal(stops, HealthModelBuildReview.Stops(plan, expectedPlan));
    }
}
