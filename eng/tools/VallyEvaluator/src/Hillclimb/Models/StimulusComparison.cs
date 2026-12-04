// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record StimulusComparison(
    string StimulusKey,
    string? Model,
    bool? BaselinePassed,
    bool? CandidatePassed,
    bool BaselineFlaky,
    bool CandidateFlaky,
    string Change);
