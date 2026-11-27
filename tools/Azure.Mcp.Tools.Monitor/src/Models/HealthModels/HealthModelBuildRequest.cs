// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>What to build in one health model, and how far to go.</summary>
public sealed record HealthModelBuildRequest(
    string Manifest,
    HealthModelBuildMode Mode,
    string? ExpectedPlan = null,
    HealthModelBuildOutput? Output = null);
