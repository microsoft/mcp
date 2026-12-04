// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// Aggregated result for one stimulus and model across all runs.
/// </summary>
/// <param name="Passed">Majority verdict after applying must-pass graders.</param>
/// <param name="Flaky">True when runs disagree; a flaky stimulus cannot count as an improvement or regression on its own.</param>
public sealed record StimulusSummary(
    string StimulusKey,
    string? Model,
    int Trials,
    int PassedTrials,
    int ErroredTrials,
    bool Passed,
    bool Flaky,
    double? MedianScore,
    IReadOnlyList<string> FailedGraders,
    IReadOnlyList<string> FailedMustPassGraders);
