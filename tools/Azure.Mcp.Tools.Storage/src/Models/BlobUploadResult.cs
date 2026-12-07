// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Storage.Models;

public sealed record BlobUploadResult(
    string Blob,
    string Container,
    string UploadedFile,
    DateTimeOffset LastModified,
    [property: JsonPropertyName("eTag")] string ETag,
    [property: JsonPropertyName("md5Hash")] string? MD5Hash
);
