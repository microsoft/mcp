// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// One <c>trial-result</c> line from a Vally <c>results.jsonl</c> file.
/// </summary>
public sealed record TrialResult(
    string StimulusKey,
    string Prompt,
    string? Model,
    int TrialIndex,
    string Status,
    bool Passed,
    double? Score,
    IReadOnlyList<GraderOutcome> Graders,
    IReadOnlyList<TrajectoryStep> Steps,
    string? Error);
