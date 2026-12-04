// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record ParsedResults(IReadOnlyList<TrialResult> Trials, IReadOnlyList<string> Errors);
