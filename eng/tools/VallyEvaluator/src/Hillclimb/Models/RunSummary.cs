// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record RunSummary(
    int TrialCount,
    int ErroredTrials,
    double PassRate,
    IReadOnlyList<StimulusSummary> Stimuli,
    IReadOnlyList<string> ParseErrors);
