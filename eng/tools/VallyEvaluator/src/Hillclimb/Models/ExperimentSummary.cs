// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// Output of the <c>validate</c> phase. Hashes freeze the specs for the rest of the run.
/// </summary>
public sealed record ExperimentSummary(
    string Id,
    string Issue,
    string Status,
    string Environment,
    string ExperimentDirectory,
    string? DevSpec,
    string? HeldOutSpec,
    string? Instructions,
    IReadOnlyList<string> AgentEnvironments,
    IReadOnlyList<string> Models,
    int Runs,
    int MaxIterations,
    int MaxPaidTrials,
    int TimeoutMinutes,
    string? JudgeModel,
    IReadOnlyList<string> EditablePaths,
    IReadOnlyList<string> FrozenPaths,
    IReadOnlyList<string> UnitTests,
    bool ImprovementAgentEnabled,
    string? ImprovementAgentModel,
    string DraftPullRequest,
    IReadOnlyDictionary<string, string> FileHashes,
    IReadOnlyList<string> ValidationErrors);
