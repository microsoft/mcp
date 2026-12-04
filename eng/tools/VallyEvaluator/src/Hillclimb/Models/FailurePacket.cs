// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// What the editing agent reads between iterations. Built from dev-split failures only.
/// </summary>
public sealed record FailurePacket(
    string ExperimentId,
    string Issue,
    int Iteration,
    string Decision,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<PacketFailure> Failures,
    IReadOnlyList<string> EditablePaths,
    IReadOnlyList<string> FrozenPaths,
    IReadOnlyList<string> Hints,
    IReadOnlyList<PriorIteration> PriorIterations,
    SourceIdentity? Source,
    string? ReplayCommand,
    string ResultsPath);
