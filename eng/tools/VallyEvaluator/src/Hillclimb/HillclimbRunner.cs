// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Implements the deterministic phases of the hillclimbing loop. Building, running Vally and editing
/// source are done by <c>eng/scripts/Invoke-McpHillclimb.ps1</c> and the editing agent.
/// </summary>
internal static class HillclimbRunner
{
    public const int Success = 0;
    public const int Failure = 1;
    public const int NotRunnable = 2;

    public static int Run(HillclimbConfiguration config, string repositoryRoot, TextWriter stdout, TextWriter stderr)
    {
        try
        {
            return config.Phase switch
            {
                "validate" => Validate(config, repositoryRoot, stdout, stderr),
                "summarize" => Summarize(config, stdout),
                "check-paths" => CheckPaths(config, stdout),
                "compare" => Compare(config, stdout),
                "report" => Report(config, stdout),
                _ => Fail(stderr, $"Unknown hillclimb phase '{config.Phase}'. Use validate, summarize, check-paths, compare or report."),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or YamlDotNet.Core.YamlException or ArgumentException or InvalidOperationException)
        {
            return Fail(stderr, ex.Message);
        }
    }

    private static int Validate(HillclimbConfiguration config, string repositoryRoot, TextWriter stdout, TextWriter stderr)
    {
        var (experiment, directory, file) = ExperimentLoader.Load(Require(config.Experiment, "experiment"));
        var summary = ExperimentValidator.Validate(experiment, directory, file, repositoryRoot);
        Emit(JsonSerializer.Serialize(summary, HillclimbJsonContext.Default.ExperimentSummary), config.Output, stdout);

        foreach (var error in summary.ValidationErrors)
        {
            stderr.WriteLine($"{experiment.Id}: {error}");
        }

        if (summary.ValidationErrors.Count > 0)
        {
            return Failure;
        }

        return summary.Status == ExperimentStatus.Ready ? Success : NotRunnable;
    }

    private static int Summarize(HillclimbConfiguration config, TextWriter stdout)
    {
        var mustPass = string.IsNullOrEmpty(config.Experiment) ? [] : ExperimentLoader.Load(config.Experiment).Experiment.Gates.MustPassGraders;
        var summary = ResultAggregator.Aggregate(VallyResultsParser.ParseFile(Require(config.Results, "results")), mustPass);
        Emit(JsonSerializer.Serialize(summary, HillclimbJsonContext.Default.RunSummary), config.Output, stdout);
        return Success;
    }

    private static int CheckPaths(HillclimbConfiguration config, TextWriter stdout)
    {
        var experiment = ExperimentLoader.Load(Require(config.Experiment, "experiment")).Experiment;
        var result = PathPolicy.Check(ReadChangedFiles(Require(config.ChangedFiles, "changedFiles")), experiment);
        Emit(JsonSerializer.Serialize(result, HillclimbJsonContext.Default.PathCheckResult), config.Output, stdout);
        return Success;
    }

    private static int Compare(HillclimbConfiguration config, TextWriter stdout)
    {
        var experiment = ExperimentLoader.Load(Require(config.Experiment, "experiment")).Experiment;
        if (config.Split is not (HillclimbSplit.Dev or HillclimbSplit.HeldOut))
        {
            throw new ArgumentException($"'split' must be '{HillclimbSplit.Dev}' or '{HillclimbSplit.HeldOut}'.");
        }

        var outputDir = Require(config.OutputDir, "outputDir");
        Directory.CreateDirectory(outputDir);

        var mustPass = experiment.Gates.MustPassGraders;
        var baselineResults = VallyResultsParser.ParseFile(Require(config.Baseline, "baseline"));
        var candidatePath = Require(config.Candidate, "candidate");
        var candidateResults = VallyResultsParser.ParseFile(candidatePath);
        var baseline = ResultAggregator.Aggregate(baselineResults, mustPass);
        var candidate = ResultAggregator.Aggregate(candidateResults, mustPass);

        var pathCheck = string.IsNullOrEmpty(config.ChangedFiles) ? null : PathPolicy.Check(ReadChangedFiles(config.ChangedFiles), experiment);
        var source = string.IsNullOrEmpty(config.SourceSha) && string.IsNullOrEmpty(config.DiffHash)
            ? null
            : new SourceIdentity(NullIfEmpty(config.SourceSha), NullIfEmpty(config.DiffHash), NullIfEmpty(config.BuildLog));

        var decision = DecisionEngine.Decide(new DecisionInput(
            experiment,
            config.Split,
            config.Iteration,
            baseline,
            candidate,
            pathCheck,
            ParseBool(config.BuildSucceeded, "buildSucceeded"),
            ParseBool(config.TestsSucceeded, "testsSucceeded"),
            source));

        File.WriteAllText(Path.Combine(outputDir, "baseline.summary.json"), JsonSerializer.Serialize(baseline, HillclimbJsonContext.Default.RunSummary));
        File.WriteAllText(Path.Combine(outputDir, "candidate.summary.json"), JsonSerializer.Serialize(candidate, HillclimbJsonContext.Default.RunSummary));
        File.WriteAllText(Path.Combine(outputDir, "decision.json"), JsonSerializer.Serialize(decision, HillclimbJsonContext.Default.DecisionResult));

        if (config.Split == HillclimbSplit.Dev && decision.Decision is HillclimbDecision.Refine or HillclimbDecision.Reject)
        {
            var runDir = string.IsNullOrEmpty(config.RunDir) ? Path.GetDirectoryName(Path.GetFullPath(outputDir))! : config.RunDir;
            var packet = PacketWriter.Build(
                experiment,
                decision,
                candidateResults,
                candidate,
                ReadPriorIterations(runDir, config.Iteration),
                NullIfEmpty(config.ReplayCommand),
                Path.GetFullPath(candidatePath));
            PacketWriter.Write(packet, Path.Combine(runDir, $"iter-{packet.Iteration}"));
        }

        stdout.WriteLine(decision.Decision);
        return Success;
    }

    private static int Report(HillclimbConfiguration config, TextWriter stdout)
    {
        var runDir = Require(config.RunDir, "runDir");
        var report = ReportWriter.Build(runDir);
        ReportWriter.Write(report, runDir);
        stdout.WriteLine(report.FinalDecision);
        return Success;
    }

    internal static List<PriorIteration> ReadPriorIterations(string runDir, int throughIteration)
    {
        var prior = new List<PriorIteration>();
        for (var i = 1; i <= throughIteration; i++)
        {
            var dir = Path.Combine(runDir, $"iter-{i}");
            var decisionFile = Path.Combine(dir, "decision.json");
            if (!File.Exists(decisionFile))
            {
                continue;
            }

            var decision = JsonSerializer.Deserialize(File.ReadAllText(decisionFile), HillclimbJsonContext.Default.DecisionResult);
            var hypothesisFile = Path.Combine(dir, "hypothesis.md");
            var hypothesis = File.Exists(hypothesisFile) ? PacketSanitizer.Sanitize(VallyResultsParser.Truncate(File.ReadAllText(hypothesisFile))) : null;
            if (decision != null)
            {
                prior.Add(new PriorIteration(i, decision.Decision, decision.Reasons, hypothesis));
            }
        }

        return prior;
    }

    private static IEnumerable<string> ReadChangedFiles(string path) => File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l));

    private static bool? ParseBool(string value, string name)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return bool.TryParse(value, out var result) ? result : throw new ArgumentException($"'{name}' must be true or false.");
    }

    private static string Require(string value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"--{name} is required for this phase.") : value;

    private static string? NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

    private static void Emit(string json, string output, TextWriter stdout)
    {
        if (string.IsNullOrEmpty(output))
        {
            stdout.WriteLine(json);
            return;
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (dir != null)
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(output, json);
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.WriteLine(message);
        return Failure;
    }
}
