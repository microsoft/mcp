// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace VallyEvaluator.Hillclimb.Models;

/// <summary>
/// One event from a Vally trajectory: a tool call, a tool result or an assistant message.
/// </summary>
public sealed record TrajectoryStep(string Type, string? ToolName, string? Content, bool? Success);
