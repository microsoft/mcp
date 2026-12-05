// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

// Core OneLake entities
public sealed class Workspace
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Type { get; set; } = "Workspace";

    public string? CapacityId { get; set; }

    public string? DefaultDatasetStorageFormat { get; set; }

    public WorkspaceProperties? Properties { get; set; }

    public WorkspaceMetadata? Metadata { get; set; }
}

public sealed class WorkspaceProperties
{
    public DateTime? LastModified { get; set; }
}

public sealed class WorkspaceMetadata
{
    public string? RegionalServiceEndpoint { get; set; }

    public string? WorkspaceObjectId { get; set; }

    public string? WorkspacePortalUrl { get; set; }
}

public class OneLakeItem
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Type { get; set; } = string.Empty;

    public string WorkspaceId { get; set; } = string.Empty;

    public object? Definition { get; set; }

    public DateTime? CreatedDate { get; set; }

    public DateTime? LastModifiedDate { get; set; }

    public OneLakeItemMetadata? Metadata { get; set; }
}

public sealed class OneLakeItemMetadata
{
    public string? ArtifactId { get; set; }

    public string? ArtifactPortalUrl { get; set; }

    public string? ResourceType { get; set; }

    public string? BlobType { get; set; }
}

public sealed class Lakehouse : OneLakeItem
{
    public OneLakeEndpoint? SqlAnalyticsEndpoint { get; set; }

    public string? OneLakeTablesPath { get; set; }

    public string? OneLakeFilesPath { get; set; }

    public string? DefaultLakehouseSchema { get; set; }

    public string? DefaultLakehouseWorkspace { get; set; }
}

// File and directory information
public sealed class OneLakeFileInfo
{
    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public bool IsDirectory { get; set; }

    public long? Size { get; set; }

    public DateTime? LastModified { get; set; }

    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    public string? ETag { get; set; }
}

public sealed record BlobPutResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    long ContentLength,
    string ContentType,
    [property: JsonPropertyName("etag")] string? ETag,
    DateTimeOffset? LastModified,
    string? RequestId,
    string? Version = null,
    bool? RequestServerEncrypted = null,
    string? ContentMd5 = null,
    string? ContentCrc64 = null,
    string? EncryptionScope = null,
    string? EncryptionKeySha256 = null,
    string? VersionId = null,
    string? ClientRequestId = null,
    string? RootActivityId = null
);

public sealed record BlobGetResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    long? ContentLength,
    string? ContentType,
    string? Charset,
    string? ContentEncoding,
    string? ContentLanguage,
    string? ContentDisposition,
    string? ContentMd5,
    string? ContentCrc64,
    string? ContentBase64,
    string? ContentText,
    [property: JsonPropertyName("etag")] string? ETag,
    DateTimeOffset? LastModified,
    bool? RequestServerEncrypted,
    string? EncryptionScope,
    string? EncryptionKeySha256,
    string? Version,
    string? VersionId,
    string? RequestId,
    string? ClientRequestId,
    string? RootActivityId)
{
    public string? ContentFilePath { get; init; }

    public bool InlineContentTruncated { get; init; }
}

public sealed record BlobDeleteResult(
    string WorkspaceId,
    string ItemId,
    string Path,
    string? Version,
    string? VersionId,
    string? RequestId,
    string? ClientRequestId,
    string? RootActivityId);

// Request/response models
public sealed class CreateItemRequest
{
    public string DisplayName { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string? Description { get; set; }

    public object? Definition { get; set; }
}

public sealed class UpdateItemRequest
{
    public string? DisplayName { get; set; }

    public string? Description { get; set; }

    public object? Definition { get; set; }
}

// Collection response models
public sealed class WorkspacesResponse
{
    public List<Workspace> Value { get; set; } = [];

    public string? ContinuationToken { get; set; }
}

public sealed class ItemsResponse
{
    public List<OneLakeItem> Value { get; set; } = [];

    public string? ContinuationToken { get; set; }
}

public sealed class LakehousesResponse
{
    public List<Lakehouse> Value { get; set; } = [];

    public string? ContinuationToken { get; set; }
}

// Endpoint and authentication models
public sealed class OneLakeEndpoint
{
    public string? ConnectionString { get; set; }

    public string? ProvisioningStatus { get; set; }
}

// File system models for hierarchical directory views
public sealed class FileSystemItem
{
    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty; // "file" or "directory"

    public long? Size { get; set; }

    public DateTimeOffset? LastModified { get; set; }

    public string? ContentType { get; set; }

    [JsonPropertyName("etag")]
    public string? ETag { get; set; }

    public string? Permissions { get; set; }

    public string? Owner { get; set; }

    public string? Group { get; set; }

    public bool IsDirectory => Type == "directory";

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
