// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// One grader's verdict for one trial, as reported by Vally. <see cref="Type"/> is the grader type
/// (for example <c>max-repeat</c>), which can differ from the display <see cref="Name"/>.
/// </summary>
public sealed record GraderOutcome(string Name, string? Kind, bool Passed, double? Score, string? Evidence, string? Type = null);
