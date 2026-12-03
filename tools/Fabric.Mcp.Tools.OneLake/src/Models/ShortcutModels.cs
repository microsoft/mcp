// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>
/// Represents a OneLake shortcut.
/// </summary>
public sealed class OneLakeShortcut
{
    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonPropertyName("target")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutTarget? Target { get; set; }
}

/// <summary>
/// Target configuration for a shortcut.
/// </summary>
public sealed class ShortcutTarget
{
    /// <summary>
    /// Discriminator returned by GET responses. Must NOT be sent on create/update requests.
    /// </summary>
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    [JsonPropertyName("oneLake")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeShortcutTarget? OneLake { get; set; }

    [JsonPropertyName("adlsGen2")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AdlsGen2ShortcutTarget? AdlsGen2 { get; set; }

    [JsonPropertyName("amazonS3")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AmazonS3ShortcutTarget? AmazonS3 { get; set; }

    [JsonPropertyName("googleCloudStorage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public GoogleCloudStorageShortcutTarget? GoogleCloudStorage { get; set; }

    [JsonPropertyName("dataverse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DataverseShortcutTarget? Dataverse { get; set; }

    [JsonPropertyName("s3Compatible")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public S3CompatibleShortcutTarget? S3Compatible { get; set; }

    [JsonPropertyName("externalDataShare")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ExternalDataShareShortcutTarget? ExternalDataShare { get; set; }

    [JsonPropertyName("azureBlobStorage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AzureBlobStorageShortcutTarget? AzureBlobStorage { get; set; }

    [JsonPropertyName("oneDriveSharePoint")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneDriveSharePointShortcutTarget? OneDriveSharePoint { get; set; }
}

/// <summary>
/// OneLake shortcut target pointing to another OneLake location.
/// </summary>
public sealed class OneLakeShortcutTarget
{
    [JsonPropertyName("workspaceId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspaceId { get; set; }

    [JsonPropertyName("itemId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ItemId { get; set; }

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// ADLS Gen2 shortcut target.
/// </summary>
public sealed class AdlsGen2ShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Amazon S3 shortcut target.
/// </summary>
public sealed class AmazonS3ShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Google Cloud Storage shortcut target.
/// </summary>
public sealed class GoogleCloudStorageShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Dataverse shortcut target.
/// </summary>
public sealed class DataverseShortcutTarget
{
    [JsonPropertyName("environmentDomain")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EnvironmentDomain { get; set; }

    [JsonPropertyName("deltaLakeFolder")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DeltaLakeFolder { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// S3-compatible shortcut target.
/// </summary>
public sealed class S3CompatibleShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }

    [JsonPropertyName("bucket")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Bucket { get; set; }
}

/// <summary>
/// External data share shortcut target.
/// </summary>
public sealed class ExternalDataShareShortcutTarget
{
    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Azure Blob Storage shortcut target.
/// </summary>
public sealed class AzureBlobStorageShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// OneDrive / SharePoint Online shortcut target.
/// </summary>
public sealed class OneDriveSharePointShortcutTarget
{
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonPropertyName("subpath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonPropertyName("connectionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }

    [JsonPropertyName("updateFabricItemSensitivity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? UpdateFabricItemSensitivity { get; set; }
}

/// <summary>
/// Response from the List Shortcuts API.
/// </summary>
public sealed class ShortcutListResponse
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<OneLakeShortcut>? Value { get; set; }

    [JsonPropertyName("continuationToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }

    [JsonPropertyName("continuationUri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationUri { get; set; }
}

/// <summary>
/// Request body for the bulk create shortcuts API (POST /shortcuts/bulkCreate).
/// </summary>
public sealed class BulkCreateShortcutsRequest
{
    [JsonPropertyName("createShortcutRequests")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<CreateShortcutWithTransformRequest>? CreateShortcutRequests { get; set; }
}

/// <summary>
/// A single shortcut creation request (with optional transform).
/// </summary>
public sealed class CreateShortcutWithTransformRequest
{
    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonPropertyName("target")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutTarget? Target { get; set; }

    [JsonPropertyName("transform")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsvToDeltaTransform? Transform { get; set; }
}

/// <summary>
/// CSV-to-Delta transform definition.
/// </summary>
public sealed class CsvToDeltaTransform
{
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    [JsonPropertyName("includeSubfolders")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IncludeSubfolders { get; set; }

    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsvToDeltaTransformProperties? Properties { get; set; }
}

/// <summary>
/// Properties for the CSV-to-Delta transform.
/// </summary>
public sealed class CsvToDeltaTransformProperties
{
    [JsonPropertyName("delimiter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Delimiter { get; set; }

    [JsonPropertyName("skipFilesWithErrors")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? SkipFilesWithErrors { get; set; }

    [JsonPropertyName("useFirstRowAsHeader")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? UseFirstRowAsHeader { get; set; }
}

/// <summary>
/// Response from POST /shortcuts/bulkCreate.
/// </summary>
public sealed class BulkCreateShortcutResponse
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<CreateShortcutResponse>? Value { get; set; }
}

/// <summary>
/// Per-shortcut result in a bulk create response.
/// </summary>
public sealed class CreateShortcutResponse
{
    [JsonPropertyName("request")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutRequestInfo? Request { get; set; }

    [JsonPropertyName("result")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeShortcut? Result { get; set; }

    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; }

    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutCreateError? Error { get; set; }
}

/// <summary>
/// Original name/path echoed back in a bulk create response item.
/// </summary>
public sealed class ShortcutRequestInfo
{
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }
}

/// <summary>
/// Error details for a failed shortcut in a bulk create response.
/// </summary>
public sealed class ShortcutCreateError
{
    [JsonPropertyName("errorCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("message")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Message { get; set; }
}
