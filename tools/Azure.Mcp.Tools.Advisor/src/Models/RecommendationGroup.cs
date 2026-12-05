// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

public record RecommendationGroup(
    string Key,
    string Label,
    int Count,
    RecommendationPrioritizationSignals? PrioritizationSignals = null);
