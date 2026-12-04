// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record RunReport(
    string ExperimentId,
    string RunDirectory,
    string FinalDecision,
    IReadOnlyList<DecisionResult> Iterations);
