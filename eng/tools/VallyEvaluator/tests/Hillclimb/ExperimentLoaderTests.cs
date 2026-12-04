// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using VallyEvaluator.Hillclimb.Models;
using Xunit;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class ExperimentLoaderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "hillclimb-tests", Guid.NewGuid().ToString("N"));

    private const string ReadyYaml = """
        id: sample
        issue: microsoft/mcp#4191
        title: Sample
        status: ready
        environment: fixture
        description: Test experiment.
        splits:
          dev: dev.eval.yaml
          heldOut: heldout.eval.yaml
        agentEnvironments: [mcpevalfixture_401]
        models: [model-a]
        runs: 3
        editablePaths: ["core/**"]
        frozenPaths: ["experiments/**"]
        gates:
          minPassRate: 0.9
          maxRegressions: 0
          mustPassGraders: [tool]
        bounds:
          maxIterations: 4
        """;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public void Parse_ReadsNestedSettings()
    {
        var experiment = ExperimentLoader.Parse(ReadyYaml);

        Assert.Equal("sample", experiment.Id);
        Assert.Equal("heldout.eval.yaml", experiment.Splits.HeldOut);
        Assert.Equal(["mcpevalfixture_401"], experiment.AgentEnvironments);
        Assert.Equal(0.9, experiment.Gates.MinPassRate);
        Assert.Equal(["tool"], experiment.Gates.MustPassGraders);
        Assert.Equal(4, experiment.Bounds.MaxIterations);
        Assert.Equal(60, experiment.Bounds.TimeoutMinutes);
        Assert.False(experiment.ImprovementAgent.Enabled);
        Assert.Equal(ExperimentOutputSettings.Never, experiment.Output.DraftPullRequest);
    }

    [Fact]
    public void Parse_RejectsUnknownProperties()
    {
        Assert.ThrowsAny<YamlDotNet.Core.YamlException>(() => ExperimentLoader.Parse("id: x\ngate:\n  minPassRate: 0\n"));
    }

    [Fact]
    public void Validate_ReadyExperimentWithFrozenSpecsIsValidAndHashed()
    {
        var dir = CreateExperiment(ReadyYaml, "dev.eval.yaml", "heldout.eval.yaml");

        var (experiment, directory, file) = ExperimentLoader.Load(dir);
        var summary = ExperimentValidator.Validate(experiment, directory, file, _root);

        Assert.Empty(summary.ValidationErrors);
        Assert.Equal(3, summary.FileHashes.Count);
        Assert.Contains("experiments/sample/dev.eval.yaml", summary.FileHashes.Keys);
    }

    [Fact]
    public void Validate_RequiresSpecsToBeFrozenAndNotEditable()
    {
        var yaml = ReadyYaml.Replace("frozenPaths: [\"experiments/**\"]", "frozenPaths: []").Replace("editablePaths: [\"core/**\"]", "editablePaths: [\"**\"]");
        var dir = CreateExperiment(yaml, "dev.eval.yaml", "heldout.eval.yaml");

        var (experiment, directory, file) = ExperimentLoader.Load(dir);
        var summary = ExperimentValidator.Validate(experiment, directory, file, _root);

        Assert.Contains(summary.ValidationErrors, e => e.Contains("'frozenPaths' must cover 'experiments/sample/dev.eval.yaml'"));
        Assert.Contains(summary.ValidationErrors, e => e.Contains("'editablePaths' must not include 'experiments/sample/experiment.yaml'"));
    }

    [Fact]
    public void Validate_ReportsMissingSpecsAndBadGates()
    {
        var yaml = ReadyYaml.Replace("minPassRate: 0.9", "minPassRate: 2");
        var dir = CreateExperiment(yaml);

        var (experiment, directory, file) = ExperimentLoader.Load(dir);
        var summary = ExperimentValidator.Validate(experiment, directory, file, _root);

        Assert.Contains(summary.ValidationErrors, e => e.StartsWith("'splits.dev' file not found"));
        Assert.Contains(summary.ValidationErrors, e => e.StartsWith("'gates.minPassRate'"));
    }

    [Fact]
    public void Validate_NotImplementedExperimentNeedsOnlyMetadata()
    {
        var dir = CreateExperiment("id: sample\nissue: microsoft/mcp#4190\nstatus: not-implemented\nenvironment: live\n");

        var (experiment, directory, file) = ExperimentLoader.Load(dir);
        var summary = ExperimentValidator.Validate(experiment, directory, file, _root);

        Assert.Empty(summary.ValidationErrors);
        Assert.Equal(ExperimentStatus.NotImplemented, summary.Status);
    }

    private string CreateExperiment(string yaml, params string[] specs)
    {
        var dir = Path.Combine(_root, "experiments", "sample");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, ExperimentLoader.FileName), yaml);
        foreach (var spec in specs)
        {
            File.WriteAllText(Path.Combine(dir, spec), "name: x\n");
        }

        return dir;
    }
}
