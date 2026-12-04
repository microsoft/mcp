// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Configuration;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Command-line settings for <c>--mode hillclimb</c>. Paths may be absolute or relative to the current directory.
/// </summary>
public sealed class HillclimbConfiguration
{
    /// <summary>
    /// <c>validate</c>, <c>summarize</c>, <c>check-paths</c>, <c>compare</c> or <c>report</c>.
    /// </summary>
    [ConfigurationKeyName("phase")]
    public string Phase { get; set; } = string.Empty;

    /// <summary>
    /// Experiment directory or <c>experiment.yaml</c> path.
    /// </summary>
    [ConfigurationKeyName("experiment")]
    public string Experiment { get; set; } = string.Empty;

    /// <summary>
    /// Vally <c>results.jsonl</c> for the baseline build.
    /// </summary>
    [ConfigurationKeyName("baseline")]
    public string Baseline { get; set; } = string.Empty;

    /// <summary>
    /// Vally <c>results.jsonl</c> for the candidate build.
    /// </summary>
    [ConfigurationKeyName("candidate")]
    public string Candidate { get; set; } = string.Empty;

    /// <summary>
    /// Vally <c>results.jsonl</c> to summarize.
    /// </summary>
    [ConfigurationKeyName("results")]
    public string Results { get; set; } = string.Empty;

    /// <summary>
    /// Directory that receives this iteration's <c>decision.json</c> and summaries.
    /// </summary>
    [ConfigurationKeyName("outputDir")]
    public string OutputDir { get; set; } = string.Empty;

    /// <summary>
    /// Run directory (<c>&lt;OutputRoot&gt;/&lt;run-id&gt;</c>). Prior iterations are read from it and the next packet is written into it.
    /// </summary>
    [ConfigurationKeyName("runDir")]
    public string RunDir { get; set; } = string.Empty;

    /// <summary>
    /// File to write JSON output to. Defaults to standard output.
    /// </summary>
    [ConfigurationKeyName("output")]
    public string Output { get; set; } = string.Empty;

    [ConfigurationKeyName("iteration")]
    public int Iteration { get; set; }

    /// <summary>
    /// <c>dev</c> (default) or <c>heldout</c>.
    /// </summary>
    [ConfigurationKeyName("split")]
    public string Split { get; set; } = HillclimbSplit.Dev;

    /// <summary>
    /// File listing changed repository paths, one per line (for example, <c>git diff --name-only</c> output).
    /// </summary>
    [ConfigurationKeyName("changedFiles")]
    public string ChangedFiles { get; set; } = string.Empty;

    [ConfigurationKeyName("buildSucceeded")]
    public string BuildSucceeded { get; set; } = string.Empty;

    [ConfigurationKeyName("testsSucceeded")]
    public string TestsSucceeded { get; set; } = string.Empty;

    [ConfigurationKeyName("sourceSha")]
    public string SourceSha { get; set; } = string.Empty;

    [ConfigurationKeyName("diffHash")]
    public string DiffHash { get; set; } = string.Empty;

    [ConfigurationKeyName("buildLog")]
    public string BuildLog { get; set; } = string.Empty;

    [ConfigurationKeyName("replayCommand")]
    public string ReplayCommand { get; set; } = string.Empty;
}
