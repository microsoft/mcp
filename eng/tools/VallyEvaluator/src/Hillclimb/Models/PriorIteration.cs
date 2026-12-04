// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record PriorIteration(int Iteration, string Decision, IReadOnlyList<string> Reasons, string? Hypothesis);
