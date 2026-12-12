// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents the version history of a single OSDU record.
/// </summary>
public sealed record RecordVersionsResponse
{
    public required string RecordId { get; init; }

    /// <summary>
    /// Gets the numeric version identifiers, ordered from oldest to newest.
    /// </summary>
    public required IReadOnlyList<long> Versions { get; init; }
}
