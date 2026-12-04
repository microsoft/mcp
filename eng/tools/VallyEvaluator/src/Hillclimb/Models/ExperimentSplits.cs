// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// Paths, relative to the experiment directory, of the frozen Vally eval specs.
/// </summary>
public sealed class ExperimentSplits
{
    public string Dev { get; set; } = string.Empty;

    /// <summary>
    /// The held-out spec. Its content and results never appear in failure packets.
    /// </summary>
    public string? HeldOut { get; set; }
}
