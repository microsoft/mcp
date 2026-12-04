// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed class ExperimentGates
{
    /// <summary>
    /// Minimum fraction of stimuli that must pass (by majority over runs) for a candidate to be accepted.
    /// </summary>
    public double MinPassRate { get; set; } = 1.0;

    /// <summary>
    /// Maximum number of stimuli that passed reliably at baseline and may fail in the candidate.
    /// </summary>
    public int MaxRegressions { get; set; }

    /// <summary>
    /// Names of graders that act as hard gates. A stimulus fails when one of them fails in most runs,
    /// whatever the other graders report.
    /// </summary>
    public List<string> MustPassGraders { get; set; } = [];
}
