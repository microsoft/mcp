// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record DecisionResult(
    string ExperimentId,
    string Split,
    int Iteration,
    string Decision,
    IReadOnlyList<string> Reasons,
    double BaselinePassRate,
    double CandidatePassRate,
    IReadOnlyList<StimulusComparison> Comparisons,
    PathCheckResult? PathCheck,
    SourceIdentity? Source);
