// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <param name="Tier"><c>scoped</c> when only tool code changed; <c>full</c> otherwise.</param>
public sealed record PathCheckResult(
    IReadOnlyList<string> ChangedFiles,
    IReadOnlyList<string> FrozenViolations,
    IReadOnlyList<string> OutsideEditable,
    string Tier,
    IReadOnlyList<string> Toolsets)
{
    public bool HasViolations => FrozenViolations.Count > 0 || OutsideEditable.Count > 0;
}
