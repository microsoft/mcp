// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public static class ExperimentStatus
{
    public const string Ready = "ready";
    public const string NotImplemented = "not-implemented";
    public const string Blocked = "blocked";

    public static readonly IReadOnlyList<string> All = [Ready, NotImplemented, Blocked];
}
