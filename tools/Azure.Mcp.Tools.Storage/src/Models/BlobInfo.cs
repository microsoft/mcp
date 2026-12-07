// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Storage.Models;

// Lightweight projection of BlobProperties with commonly useful metadata.
// Keep property names stable; only add new nullable properties to extend.
public sealed record BlobInfo(
    string Name,
    DateTimeOffset? LastModified,
    [property: JsonPropertyName("eTag")] string? ETag,
    long? ContentLength,
    string ContentType,
    byte[]? ContentHash,
    string? BlobType,
    IDictionary<string, string> Metadata,
    string? LeaseStatus,
    string? LeaseState,
    string? LeaseDuration,
    string? CopyStatus,
    Uri? CopySource,
    DateTimeOffset? CopyCompletedOn,
    string? AccessTier,
    DateTimeOffset? AccessTierChangedOn,
    bool? HasLegalHold,
    DateTimeOffset? CreatedOn,
    string? ArchiveStatus,
    string? VersionId);
