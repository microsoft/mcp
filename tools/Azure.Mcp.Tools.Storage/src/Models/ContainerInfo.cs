// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Storage.Models;

// Lightweight projection of ContainerProperties with commonly useful metadata.
// Keep property names stable; only add new nullable properties to extend.
public sealed record ContainerInfo(
    string Name,
    DateTimeOffset LastModified,
    [property: JsonPropertyName("eTag")] string? ETag,
    IDictionary<string, string> Metadata,
    string? LeaseStatus,
    string? LeaseState,
    string? LeaseDuration,
    string? PublicAccess,
    bool? HasImmutabilityPolicy,
    bool? HasLegalHold,
    DateTimeOffset? DeletedOn,
    int? RemainingRetentionDays,
    bool HasImmutableStorageWithVersioning);
