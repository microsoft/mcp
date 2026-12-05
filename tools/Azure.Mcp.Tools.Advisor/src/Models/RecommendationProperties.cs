// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>Properties returned for an Azure Advisor recommendation.</summary>
public sealed record RecommendationProperties(
    string? Category,
    string? Impact = null,
    string? ImpactedField = null,
    string? ImpactedValue = null,
    string? RecommendationStatus = null,
    string? CompletionType = null,
    string? RecommendationDismissReason = null,
    DateTimeOffset? PostponedUntilDateTime = null,
    DateTimeOffset? LastRefreshed = null,
    DateTimeOffset? LastUpdated = null,
    DateTimeOffset? CreatedTime = null,
    string? RecommendationTypeId = null,
    RecommendationShortDescription? ShortDescription = null,
    IReadOnlyDictionary<string, JsonElement>? Metadata = null,
    IReadOnlyDictionary<string, JsonElement>? ExtendedProperties = null,
    RecommendationResourceMetadata? ResourceMetadata = null,
    string? Risk = null,
    string? Description = null,
    string? Label = null,
    string? LearnMoreLink = null,
    string? PotentialBenefits = null,
    JsonElement? Actions = null,
    JsonElement? Remediation = null,
    IReadOnlyDictionary<string, JsonElement>? ExposedMetadataProperties = null,
    JsonElement? TrackedProperties = null,
    JsonElement? Review = null,
    JsonElement? ResourceWorkload = null,
    string? SourceSystem = null,
    string? Notes = null,
    string? ServiceGroupId = null,
    string? Criticality = null,
    double? CriticalityScore = null,
    DateTimeOffset? ScoreChangedAt = null,
    JsonElement? Savings = null,
    JsonElement? SignalBreakdown = null);
