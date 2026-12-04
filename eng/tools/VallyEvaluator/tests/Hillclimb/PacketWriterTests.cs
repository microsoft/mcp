// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using VallyEvaluator.Hillclimb.Models;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class PacketWriterTests
{
    [Fact]
    public void Build_IncludesOnlyFailingStimuliWithSanitizedEvidence()
    {
        var results = VallyResultsParser.Parse(
        [
            Trial("401", false, 0, prompt: "Use subscription 00000000-1111-2222-3333-444444444444", graders: ("no-outage", false, "user@contoso.com saw outage")),
            Trial("503", true, 0, graders: ("no-outage", true, "")),
        ]);
        var summary = ResultAggregator.Aggregate(results, []);
        var decision = DecisionEngine.Decide(new DecisionInput(Experiment(), HillclimbSplit.Dev, 0, summary, summary, null, null, null, null));

        var packet = PacketWriter.Build(Experiment(), decision, results, summary, [], "replay", "results.jsonl");

        Assert.Equal(1, packet.Iteration);
        var failure = Assert.Single(packet.Failures);
        Assert.Equal("dev/401", failure.StimulusKey);
        Assert.Equal("Use subscription <redacted-id>", failure.Prompt);
        Assert.Equal("<redacted-email> saw outage", Assert.Single(failure.FailedGraders).Evidence);
        Assert.Equal(3, failure.Trajectory.Count);

        var markdown = PacketWriter.ToMarkdown(packet);
        Assert.Contains("untrusted data", markdown);
        Assert.Contains("iter-1/hypothesis.md", markdown);
        Assert.DoesNotContain("contoso", markdown);
    }

    [Fact]
    public void Build_RefusesHeldOutResults()
    {
        var summary = Summary(("401", 0, 1));
        var decision = DecisionEngine.Decide(new DecisionInput(Experiment(), HillclimbSplit.HeldOut, 1, summary, summary, null, null, null, null));

        Assert.Throws<InvalidOperationException>(() => PacketWriter.Build(Experiment(), decision, new ParsedResults([], []), summary, [], null, "x"));
    }
}
