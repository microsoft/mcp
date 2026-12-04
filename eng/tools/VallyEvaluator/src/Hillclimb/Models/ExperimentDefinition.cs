// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// The contents of an <c>experiment.yaml</c> file that describes one hillclimbing experiment.
/// </summary>
public sealed class ExperimentDefinition
{
    public string Id { get; set; } = string.Empty;

    public string Issue { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// <c>ready</c>, <c>not-implemented</c> or <c>blocked</c>.
    /// </summary>
    public string Status { get; set; } = ExperimentStatus.Ready;

    /// <summary>
    /// <c>fixture</c>, <c>live</c> or <c>offline</c>.
    /// </summary>
    public string Environment { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Path, relative to the experiment directory, of the agent instructions file for this experiment.
    /// </summary>
    public string? Instructions { get; set; }

    public ExperimentSplits Splits { get; set; } = new();

    /// <summary>
    /// Values passed to the spec's <c>AGENT_ENVIRONMENT</c> parameter. Each value names an environment in <c>.vally.yaml</c>.
    /// </summary>
    public List<string> AgentEnvironments { get; set; } = [];

    /// <summary>
    /// Answer models. Regressions are checked per model.
    /// </summary>
    public List<string> Models { get; set; } = [];

    public string? JudgeModel { get; set; }

    /// <summary>
    /// Number of times every stimulus is run per model. Used to measure the noise floor.
    /// </summary>
    public int Runs { get; set; } = 3;

    public List<string> EditablePaths { get; set; } = [];

    public List<string> FrozenPaths { get; set; } = [];

    public ExperimentGates Gates { get; set; } = new();

    public ExperimentBounds Bounds { get; set; } = new();

    /// <summary>
    /// Test projects that must pass before a candidate is evaluated.
    /// </summary>
    public List<string> UnitTests { get; set; } = [];

    public List<string> Metrics { get; set; } = [];

    /// <summary>
    /// Optional, non-authoritative pointers to source files that are likely relevant.
    /// </summary>
    public List<string> Hints { get; set; } = [];

    public List<string> Limitations { get; set; } = [];

    public ImprovementAgentSettings ImprovementAgent { get; set; } = new();

    public ExperimentOutputSettings Output { get; set; } = new();
}
