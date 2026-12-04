// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed class ExperimentBounds
{
    public int MaxIterations { get; set; } = 5;

    /// <summary>
    /// Maximum number of paid agent trials per run (stimuli x models x runs x phases). Zero means unbounded.
    /// </summary>
    public int MaxPaidTrials { get; set; }

    public int TimeoutMinutes { get; set; } = 60;
}
