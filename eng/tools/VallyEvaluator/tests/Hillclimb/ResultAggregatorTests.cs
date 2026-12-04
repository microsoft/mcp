// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class ResultAggregatorTests
{
    [Fact]
    public void Aggregate_UsesMajorityVoteAndMarksDisagreementAsFlaky()
    {
        var summary = Summary(("a", 2, 3), ("b", 1, 3), ("c", 3, 3));

        Assert.Equal(3, summary.Stimuli.Count);
        Assert.True(summary.Stimuli[0].Passed);
        Assert.True(summary.Stimuli[0].Flaky);
        Assert.False(summary.Stimuli[1].Passed);
        Assert.True(summary.Stimuli[2].Passed);
        Assert.False(summary.Stimuli[2].Flaky);
        Assert.Equal(2.0 / 3, summary.PassRate, 3);
    }

    [Fact]
    public void Aggregate_TieIsNotAPass()
    {
        Assert.False(Assert.Single(Summary(("a", 1, 2)).Stimuli).Passed);
    }

    [Fact]
    public void Aggregate_FailsStimulusWhenMustPassGraderFailsInMostTrials()
    {
        string[] lines =
        [
            Trial("a", true, 0, graders: [("judge", true, ""), ("tool", false, "missing")]),
            Trial("a", true, 1, graders: [("judge", true, ""), ("tool", false, "missing")]),
            Trial("a", true, 2, graders: [("judge", true, ""), ("tool", true, "")]),
        ];

        var withGate = ResultAggregator.Aggregate(VallyResultsParser.Parse(lines), ["tool"]);
        var withoutGate = ResultAggregator.Aggregate(VallyResultsParser.Parse(lines), []);

        var gated = Assert.Single(withGate.Stimuli);
        Assert.False(gated.Passed);
        Assert.Equal(["tool"], gated.FailedMustPassGraders);
        Assert.True(Assert.Single(withoutGate.Stimuli).Passed);
    }

    [Fact]
    public void Aggregate_MatchesMustPassGraderByType()
    {
        string[] lines = [.. Enumerable.Range(0, 3).Select(i =>
        {
            var record = System.Text.Json.Nodes.JsonNode.Parse(Trial("a", true, i, graders: [("max-repeat max 2", false, "repeated")]))!;
            record["gradeResult"]!["details"]![0]!["graderType"] = "max-repeat";
            return record.ToJsonString();
        })];

        var gated = Assert.Single(ResultAggregator.Aggregate(VallyResultsParser.Parse(lines), ["max-repeat"]).Stimuli);

        Assert.False(gated.Passed);
        Assert.Equal(["max-repeat max 2"], gated.FailedMustPassGraders);
    }

    [Fact]
    public void Aggregate_GroupsByModel()
    {
        var summary = ResultAggregator.Aggregate(VallyResultsParser.Parse([Trial("a", true, model: "m1"), Trial("a", false, model: "m2")]), []);

        Assert.Equal(2, summary.Stimuli.Count);
    }

    [Theory]
    [InlineData(new double[] { 0.2, 0.9, 0.5 }, 0.5)]
    [InlineData(new double[] { 0.2, 0.4, 0.6, 1.0 }, 0.5)]
    public void Median_ReturnsMiddleValue(double[] values, double expected)
    {
        Assert.Equal(expected, ResultAggregator.Median(values));
    }

    [Fact]
    public void Median_EmptyIsUnknownNotZero()
    {
        Assert.Null(ResultAggregator.Median([]));
    }
}
