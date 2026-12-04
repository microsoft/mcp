// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using VallyEvaluator.Hillclimb;
using VallyEvaluator.Hillclimb.Models;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class HillclimbRunnerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "hillclimb-runner-tests", Guid.NewGuid().ToString("N"));

    public HillclimbRunnerTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "exp"));
        File.WriteAllText(Path.Combine(_root, "exp", ExperimentLoader.FileName), """
            id: exp
            issue: microsoft/mcp#4191
            environment: fixture
            editablePaths: ["core/**"]
            frozenPaths: ["eng/**"]
            bounds: { maxIterations: 3 }
            """);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public void Compare_WritesDecisionNextPacketAndReport()
    {
        var baseline = WriteResults("baseline.jsonl", Trial("401", false, 0), Trial("503", true, 0));
        var refine = WriteResults("c1.jsonl", Trial("401", false, 0), Trial("503", true, 0));
        var accept = WriteResults("c2.jsonl", Trial("401", true, 0), Trial("503", true, 0));
        var runDir = Path.Combine(_root, "run");
        var changed = Path.Combine(_root, "changed.txt");
        File.WriteAllLines(changed, ["core/Microsoft.Mcp.Core/src/A.cs"]);

        Assert.Equal(HillclimbDecision.Refine, RunCompare(baseline, refine, runDir, 1, changed));
        File.WriteAllText(Path.Combine(runDir, "iter-1", "hypothesis.md"), "Message ignores status code.");
        Assert.True(File.Exists(Path.Combine(runDir, "iter-2", "packet.md")));

        Assert.Equal(HillclimbDecision.AcceptDev, RunCompare(baseline, accept, runDir, 2, changed));
        Assert.False(File.Exists(Path.Combine(runDir, "iter-3", "packet.md")));

        var prior = HillclimbRunner.ReadPriorIterations(runDir, 2);
        Assert.Equal("Message ignores status code.", prior[0].Hypothesis);

        var output = new StringWriter();
        Assert.Equal(HillclimbRunner.Success, HillclimbRunner.Run(new HillclimbConfiguration { Phase = "report", RunDir = runDir }, _root, output, TextWriter.Null));
        Assert.Equal(HillclimbDecision.AcceptDev, output.ToString().Trim());
        var report = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(runDir, "results.json")), HillclimbJsonContext.Default.RunReport);
        Assert.Equal(2, report!.Iterations.Count);
        Assert.Contains("has not been validated", File.ReadAllText(Path.Combine(runDir, "report.md")));
    }

    [Fact]
    public void Run_UnknownPhaseFails()
    {
        var error = new StringWriter();

        Assert.Equal(HillclimbRunner.Failure, HillclimbRunner.Run(new HillclimbConfiguration { Phase = "nope" }, _root, TextWriter.Null, error));
        Assert.Contains("Unknown hillclimb phase", error.ToString());
    }

    [Fact]
    public void Validate_NotImplementedExperimentReturnsNotRunnable()
    {
        File.WriteAllText(Path.Combine(_root, "exp", ExperimentLoader.FileName), "id: exp\nissue: microsoft/mcp#4190\nstatus: not-implemented\nenvironment: live\n");

        var code = HillclimbRunner.Run(new HillclimbConfiguration { Phase = "validate", Experiment = Path.Combine(_root, "exp") }, _root, TextWriter.Null, TextWriter.Null);

        Assert.Equal(HillclimbRunner.NotRunnable, code);
    }

    private string RunCompare(string baseline, string candidate, string runDir, int iteration, string changed)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = HillclimbRunner.Run(
            new HillclimbConfiguration
            {
                Phase = "compare",
                Experiment = Path.Combine(_root, "exp"),
                Baseline = baseline,
                Candidate = candidate,
                OutputDir = Path.Combine(runDir, $"iter-{iteration}"),
                RunDir = runDir,
                Iteration = iteration,
                ChangedFiles = changed,
                BuildSucceeded = "true",
                SourceSha = "abc",
            },
            _root,
            output,
            error);

        Assert.True(code == HillclimbRunner.Success, error.ToString());
        return output.ToString().Trim();
    }

    private string WriteResults(string name, params string[] lines)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllLines(path, lines);
        return path;
    }
}
