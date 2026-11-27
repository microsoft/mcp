// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// The steps a manifest takes against a health model, in the order to run them, and the ID that stands for exactly
/// these steps on exactly these live values. Two plans share an ID only when an apply of one does what the other showed.
/// </summary>
internal sealed record HealthModelBuildPlan(IReadOnlyList<HealthModelBuildStep> Steps, string PlanId);
