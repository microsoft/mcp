// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed class ExperimentOutputSettings
{
    public const string Never = "never";
    public const string AcceptedCandidateOnly = "accepted-candidate-only";

    /// <summary>
    /// <c>never</c> (default) or <c>accepted-candidate-only</c>.
    /// </summary>
    public string DraftPullRequest { get; set; } = Never;
}
