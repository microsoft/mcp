// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Advisor.Models;

public record RecommendationGroup(
    string Key,
    string Label,
    int Count,
    RecommendationPrioritizationSignals? PrioritizationSignals = null);
