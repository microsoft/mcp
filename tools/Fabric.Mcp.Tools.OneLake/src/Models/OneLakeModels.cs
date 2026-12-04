// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

// Core OneLake entities
public sealed class Workspace
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    public string Type { get; set; } = "Workspace";

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CapacityId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultDatasetStorageFormat { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkspaceProperties? Properties { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkspaceMetadata? Metadata { get; set; }
}

public sealed class WorkspaceProperties
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModified { get; set; }
}

public sealed class WorkspaceMetadata
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? RegionalServiceEndpoint { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspaceObjectId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspacePortalUrl { get; set; }
}

public class OneLakeItem
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    public string Type { get; set; } = string.Empty;

    public string WorkspaceId { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? CreatedDate { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModifiedDate { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeItemMetadata? Metadata { get; set; }
}

public sealed class OneLakeItemMetadata
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ArtifactId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ArtifactPortalUrl { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceType { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? BlobType { get; set; }
}

public sealed class Lakehouse : OneLakeItem
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeEndpoint? SqlAnalyticsEndpoint { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OneLakeTablesPath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OneLakeFilesPath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultLakehouseSchema { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultLakehouseWorkspace { get; set; }
}

// File and directory information
public sealed class OneLakeFileInfo
{
    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public bool IsDirectory { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Size { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModified { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ETag { get; set; }
}

public sealed record BlobPutResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    long ContentLength,
    string ContentType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("etag")] string? ETag,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastModified,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("version")] string? Version = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("requestServerEncrypted")] bool? RequestServerEncrypted = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("contentMd5")] string? ContentMd5 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("contentCrc64")] string? ContentCrc64 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("encryptionScope")] string? EncryptionScope = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("encryptionKeySha256")] string? EncryptionKeySha256 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("versionId")] string? VersionId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("clientRequestId")] string? ClientRequestId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("rootActivityId")] string? RootActivityId = null
);

public sealed record BlobGetResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? ContentLength,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Charset,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentEncoding,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentLanguage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentDisposition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentMd5,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentCrc64,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentBase64,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentText,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)][property: JsonPropertyName("etag")] string? ETag,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastModified,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? RequestServerEncrypted,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionScope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionKeySha256,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VersionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClientRequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RootActivityId)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentFilePath { get; init; }

    public bool InlineContentTruncated { get; init; }
}

public sealed record BlobDeleteResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VersionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClientRequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RootActivityId);

// Request/response models
public sealed class CreateItemRequest
{
    public string DisplayName { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }
}

public sealed class UpdateItemRequest
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DisplayName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }
}

// Collection response models
public sealed class WorkspacesResponse
{
    public List<Workspace> Value { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

public sealed class ItemsResponse
{
    public List<OneLakeItem> Value { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

public sealed class LakehousesResponse
{
    public List<Lakehouse> Value { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

// Endpoint and authentication models
public sealed class OneLakeEndpoint
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionString { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningStatus { get; set; }
}

// File system models for hierarchical directory views
public sealed class FileSystemItem
{
    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty; // "file" or "directory"

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Size { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? LastModified { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ETag { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Permissions { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Owner { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Group { get; set; }

    public bool IsDirectory => Type == "directory";

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<FileSystemItem>? Children { get; set; }
}

// Configuration and constants
public static class OneLakeEndpoints
{
    public const string FabricApiBaseUrl = "https://api.fabric.microsoft.com/v1";
    public const string FabricScope = "https://api.fabric.microsoft.com/.default";
    public const string StorageScope = "https://storage.azure.com/.default";

    public const string OneLakeDataPlaneBaseUrl = "https://api.onelake.fabric.microsoft.com";
    public const string OneLakeDataPlaneDfsBaseUrl = "https://onelake.dfs.fabric.microsoft.com";
    public const string OneLakeDataPlaneBlobBaseUrl = "https://onelake.blob.fabric.microsoft.com";
    public const string OneLakeTableApiBaseUrl = "https://onelake.table.fabric.microsoft.com";

    public static readonly string[] FabricScopes = [FabricScope];

    public static string GetFabricApiBaseUrl() => FabricApiBaseUrl;

    public static string GetFabricScope() => FabricScope;
}
