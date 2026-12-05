// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// Remediation metadata, safety flags, inline artifacts, and human-readable methods for a recommendation type.
/// </summary>
public sealed record RemediationProperties
{
    public string? RecommendationTypeId { get; init; }

    public string? OutputType { get; init; }

    public bool? Destructive { get; init; }

    public bool? Reversible { get; init; }

    public bool? Grounded { get; init; }

    public string? Confidence { get; init; }

    public double? Version { get; init; }

    public List<RemediationArtifact>? Artifacts { get; init; }

    public List<RemediationMethod>? Methods { get; init; }
}
