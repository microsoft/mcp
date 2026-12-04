// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record PacketFailure(
    string StimulusKey,
    string? Model,
    string Prompt,
    string Change,
    int PassedTrials,
    int Trials,
    IReadOnlyList<GraderOutcome> FailedGraders,
    IReadOnlyList<TrajectoryStep> Trajectory);
