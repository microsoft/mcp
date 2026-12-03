// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents the legal-tag envelope carried on every OSDU record.
/// </summary>
public sealed record RecordLegal
{
    [JsonPropertyName("legaltags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? LegalTags { get; init; }

    [JsonPropertyName("otherRelevantDataCountries")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? OtherRelevantDataCountries { get; init; }

    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; init; }
}
