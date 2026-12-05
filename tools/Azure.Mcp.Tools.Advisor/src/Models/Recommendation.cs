// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

public sealed record Recommendation(
    [property:  JsonPropertyOrder(4)] RecommendationProperties Properties,
    [property:  JsonPropertyOrder(1)] string? Id = null,
    [property:  JsonPropertyOrder(2)] string? Name = null,
    [property:  JsonPropertyOrder(3)] string? Type = null,
    [property:  JsonPropertyOrder(5)] string? SubscriptionName = null);
