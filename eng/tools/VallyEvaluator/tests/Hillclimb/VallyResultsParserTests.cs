// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class VallyResultsParserTests
{
    [Fact]
    public void Parse_ReadsTrialGradersAndTrajectory()
    {
        var results = VallyResultsParser.Parse([Trial("401", false, 2, graders: ("no-outage", false, "matched 'service unavailable'"))]);

        var trial = Assert.Single(results.Trials);
        Assert.Empty(results.Errors);
        Assert.Equal("dev/401", trial.StimulusKey);
        Assert.Equal("Generate a command", trial.Prompt);
        Assert.Equal("gpt-test", trial.Model);
        Assert.Equal(2, trial.TrialIndex);
        Assert.False(trial.Passed);
        var grader = Assert.Single(trial.Graders);
        Assert.Equal("no-outage", grader.Name);
        Assert.False(grader.Passed);
        Assert.Collection(
            trial.Steps,
            s => Assert.Equal(("tool_call", "extension_cli_generate"), (s.Type, s.ToolName)),
            s => Assert.Equal((false, "Service unavailable. 401"), (s.Success, s.Content)),
            s => Assert.Equal("Try again later.", s.Content));
    }

    [Fact]
    public void Parse_ReportsMalformedLinesAndSkipsOtherRecordTypes()
    {
        var results = VallyResultsParser.Parse(["{not json", """{"type":"run-summary"}""", "", Trial("ok", true)]);

        Assert.Single(results.Trials);
        var error = Assert.Single(results.Errors);
        Assert.StartsWith("Line 1:", error);
    }

    [Fact]
    public void Parse_ErroredTrialIsNeverPassing()
    {
        var results = VallyResultsParser.Parse([Trial("x", true, status: "error")]);

        Assert.False(Assert.Single(results.Trials).Passed);
    }

    [Fact]
    public void Parse_TrialWithoutStimulusIsAnError()
    {
        var results = VallyResultsParser.Parse(["""{"type":"trial-result","evalName":"dev","status":"success"}"""]);

        Assert.Empty(results.Trials);
        Assert.Contains("no stimulus", Assert.Single(results.Errors));
    }

    [Fact]
    public void Truncate_ShortensLongContent()
    {
        var value = VallyResultsParser.Truncate(new string('a', 5000));

        Assert.StartsWith(new string('a', 4000), value);
        Assert.Contains("truncated 1000 chars", value);
    }
}
