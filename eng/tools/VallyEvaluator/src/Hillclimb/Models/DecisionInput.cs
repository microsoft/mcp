// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record DecisionInput(
    ExperimentDefinition Experiment,
    string Split,
    int Iteration,
    RunSummary Baseline,
    RunSummary Candidate,
    PathCheckResult? PathCheck,
    bool? BuildSucceeded,
    bool? TestsSucceeded,
    SourceIdentity? Source);
