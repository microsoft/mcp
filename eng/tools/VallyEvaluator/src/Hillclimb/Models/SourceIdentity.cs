// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

public sealed record SourceIdentity(string? Commit, string? DiffHash, string? BuildLog);
