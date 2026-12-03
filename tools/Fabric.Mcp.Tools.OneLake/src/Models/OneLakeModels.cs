// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

// Core OneLake entities
public sealed class Workspace
{
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = "Workspace";

    [JsonPropertyName("capacityId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CapacityId { get; set; }

    [JsonPropertyName("defaultDatasetStorageFormat")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultDatasetStorageFormat { get; set; }

    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkspaceProperties? Properties { get; set; }

    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WorkspaceMetadata? Metadata { get; set; }
}

public sealed class WorkspaceProperties
{
    [JsonPropertyName("lastModified")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModified { get; set; }
}

public sealed class WorkspaceMetadata
{
    [JsonPropertyName("regionalServiceEndpoint")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? RegionalServiceEndpoint { get; set; }

    [JsonPropertyName("workspaceObjectId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspaceObjectId { get; set; }

    [JsonPropertyName("workspacePortalUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspacePortalUrl { get; set; }
}

public class OneLakeItem
{
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("workspaceId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string WorkspaceId { get; set; } = string.Empty;

    [JsonPropertyName("definition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }

    [JsonPropertyName("createdDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? CreatedDate { get; set; }

    [JsonPropertyName("lastModifiedDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModifiedDate { get; set; }

    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeItemMetadata? Metadata { get; set; }
}

public sealed class OneLakeItemMetadata
{
    [JsonPropertyName("artifactId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ArtifactId { get; set; }

    [JsonPropertyName("artifactPortalUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ArtifactPortalUrl { get; set; }

    [JsonPropertyName("resourceType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceType { get; set; }

    [JsonPropertyName("blobType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? BlobType { get; set; }
}

public sealed class Lakehouse : OneLakeItem
{
    [JsonPropertyName("sqlAnalyticsEndpoint")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeEndpoint? SqlAnalyticsEndpoint { get; set; }

    [JsonPropertyName("oneLakeTablesPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OneLakeTablesPath { get; set; }

    [JsonPropertyName("oneLakeFilesPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OneLakeFilesPath { get; set; }

    [JsonPropertyName("defaultLakehouseSchema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultLakehouseSchema { get; set; }

    [JsonPropertyName("defaultLakehouseWorkspace")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultLakehouseWorkspace { get; set; }
}

// File and directory information
public sealed class OneLakeFileInfo
{
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("isDirectory")]
    public bool IsDirectory { get; set; }

    [JsonPropertyName("size")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Size { get; set; }

    [JsonPropertyName("lastModified")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? LastModified { get; set; }

    [JsonPropertyName("contentType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ETag { get; set; }
}

public sealed record BlobPutResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("workspaceId")] string WorkspaceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("itemId")] string ItemId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("contentLength")] long ContentLength,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("etag")] string? ETag,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("lastModified")] DateTimeOffset? LastModified,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("requestId")] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("version")] string? Version = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("requestServerEncrypted")] bool? RequestServerEncrypted = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentMd5")] string? ContentMd5 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentCrc64")] string? ContentCrc64 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("encryptionScope")] string? EncryptionScope = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("encryptionKeySha256")] string? EncryptionKeySha256 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("versionId")] string? VersionId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("clientRequestId")] string? ClientRequestId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("rootActivityId")] string? RootActivityId = null
);

public sealed record BlobGetResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("workspaceId")] string WorkspaceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("itemId")] string ItemId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("path")] string Path,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentLength")] long? ContentLength,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentType")] string? ContentType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("charset")] string? Charset,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentEncoding")] string? ContentEncoding,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentLanguage")] string? ContentLanguage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentDisposition")] string? ContentDisposition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentMd5")] string? ContentMd5,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentCrc64")] string? ContentCrc64,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentBase64")] string? ContentBase64,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("contentText")] string? ContentText,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("etag")] string? ETag,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("lastModified")] DateTimeOffset? LastModified,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("requestServerEncrypted")] bool? RequestServerEncrypted,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("encryptionScope")] string? EncryptionScope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("encryptionKeySha256")] string? EncryptionKeySha256,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("version")] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("versionId")] string? VersionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("requestId")] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("clientRequestId")] string? ClientRequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("rootActivityId")] string? RootActivityId)
{
    [JsonPropertyName("contentFilePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentFilePath { get; init; }

    [JsonPropertyName("inlineContentTruncated")]
    public bool InlineContentTruncated { get; init; }
}

public sealed record BlobDeleteResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("workspaceId")] string WorkspaceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("itemId")] string ItemId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("path")] string Path,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("version")] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("versionId")] string? VersionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("requestId")] string? RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("clientRequestId")] string? ClientRequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] [property: JsonPropertyName("rootActivityId")] string? RootActivityId);

// Request/response models
public sealed class CreateItemRequest
{
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonPropertyName("definition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }
}

public sealed class UpdateItemRequest
{
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DisplayName { get; set; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    [JsonPropertyName("definition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public object? Definition { get; set; }
}

// Collection response models
public sealed class WorkspacesResponse
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<Workspace> Value { get; set; } = [];

    [JsonPropertyName("continuationToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

public sealed class ItemsResponse
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<OneLakeItem> Value { get; set; } = [];

    [JsonPropertyName("continuationToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

public sealed class LakehousesResponse
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<Lakehouse> Value { get; set; } = [];

    [JsonPropertyName("continuationToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }
}

// Endpoint and authentication models
public sealed class OneLakeEndpoint
{
    [JsonPropertyName("connectionString")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionString { get; set; }

    [JsonPropertyName("provisioningStatus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningStatus { get; set; }
}

// File system models for hierarchical directory views
public sealed class FileSystemItem
{
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = string.Empty; // "file" or "directory"

    [JsonPropertyName("size")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Size { get; set; }

    [JsonPropertyName("lastModified")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? LastModified { get; set; }

    [JsonPropertyName("contentType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ETag { get; set; }

    [JsonPropertyName("permissions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Permissions { get; set; }

    [JsonPropertyName("owner")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Owner { get; set; }

    [JsonPropertyName("group")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Group { get; set; }

    [JsonPropertyName("isDirectory")]
    public bool IsDirectory => Type == "directory";

    [JsonPropertyName("children")]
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
