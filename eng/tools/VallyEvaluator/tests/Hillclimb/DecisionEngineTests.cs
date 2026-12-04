// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using VallyEvaluator.Hillclimb.Models;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class DecisionEngineTests
{
    private static DecisionResult Decide(
        RunSummary baseline,
        RunSummary candidate,
        int iteration = 1,
        string split = HillclimbSplit.Dev,
        PathCheckResult? pathCheck = null,
        bool? build = true,
        bool? tests = true) =>
        DecisionEngine.Decide(new DecisionInput(Experiment(), split, iteration, baseline, candidate, pathCheck, build, tests, null));

    [Fact]
    public void Decide_AcceptsWhenGateMetWithoutRegressions()
    {
        var result = Decide(Summary(("401", 0, 3), ("503", 3, 3)), Summary(("401", 3, 3), ("503", 3, 3)));

        Assert.Equal(HillclimbDecision.AcceptDev, result.Decision);
        Assert.Contains(result.Comparisons, c => c.Change == ComparisonChange.Improved);
    }

    [Fact]
    public void Decide_RejectsStableRegressionEvenWhenTargetImproves()
    {
        var result = Decide(Summary(("401", 0, 3), ("503", 3, 3)), Summary(("401", 3, 3), ("503", 0, 3)));

        Assert.Equal(HillclimbDecision.Reject, result.Decision);
        Assert.Contains(result.Reasons, r => r.Contains("503"));
    }

    [Fact]
    public void Decide_FlakyChangeIsNoiseNotRegression()
    {
        var result = Decide(Summary(("401", 0, 3), ("503", 2, 3)), Summary(("401", 0, 3), ("503", 1, 3)));

        Assert.Equal(HillclimbDecision.Refine, result.Decision);
        Assert.Equal(ComparisonChange.Noisy, result.Comparisons.Single(c => c.StimulusKey == "dev/503").Change);
    }

    [Fact]
    public void Decide_BlocksWhenCandidateIsMissingAStimulus()
    {
        var result = Decide(Summary(("401", 0, 3), ("503", 3, 3)), Summary(("401", 3, 3)));

        Assert.Equal(HillclimbDecision.Blocked, result.Decision);
    }

    [Fact]
    public void Decide_BlocksWhenResultsAreEmpty()
    {
        var result = Decide(Summary(("401", 0, 3)), Summary());

        Assert.Equal(HillclimbDecision.Blocked, result.Decision);
    }

    [Fact]
    public void Decide_RejectsFrozenPathEditsBeforeLookingAtResults()
    {
        var pathCheck = PathPolicy.Check(["eng/tools/McpEvalFixture/experiments/x/dev.eval.yaml"], Experiment());

        var result = Decide(Summary(("401", 0, 3)), Summary(("401", 3, 3)), pathCheck: pathCheck);

        Assert.Equal(HillclimbDecision.Reject, result.Decision);
        Assert.Contains(result.Reasons, r => r.Contains("frozen"));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Decide_RejectsBuildOrTestFailures(bool build, bool tests)
    {
        var result = Decide(Summary(("401", 0, 3)), Summary(("401", 3, 3)), build: build, tests: tests);

        Assert.Equal(HillclimbDecision.Reject, result.Decision);
    }

    [Fact]
    public void Decide_BlocksAtMaxIterations()
    {
        var result = Decide(Summary(("401", 0, 3)), Summary(("401", 0, 3)), iteration: 3);

        Assert.Equal(HillclimbDecision.Blocked, result.Decision);
    }

    [Fact]
    public void Decide_HeldOutPassIsValidatedAndFailureIsRejected()
    {
        Assert.Equal(HillclimbDecision.Validated, Decide(Summary(("403", 0, 3)), Summary(("403", 3, 3)), split: HillclimbSplit.HeldOut).Decision);
        Assert.Equal(HillclimbDecision.Reject, Decide(Summary(("403", 0, 3)), Summary(("403", 0, 3)), split: HillclimbSplit.HeldOut).Decision);
    }
}
