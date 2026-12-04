// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public static class ComparisonChange
{
    public const string Improved = "improved";
    public const string Regressed = "regressed";
    public const string StillPassing = "still-passing";
    public const string StillFailing = "still-failing";
    public const string Noisy = "noisy";
    public const string Missing = "missing";
    public const string Added = "added";
}
