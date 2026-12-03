// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents the version history of a single OSDU record.
/// </summary>
public sealed record RecordVersionsResponse
{
    [JsonPropertyName("recordId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string RecordId { get; init; }

    /// <summary>
    /// Gets the numeric version identifiers, ordered from oldest to newest.
    /// </summary>
    [JsonPropertyName("versions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required IReadOnlyList<long> Versions { get; init; }
}
