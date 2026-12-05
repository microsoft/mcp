// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>
/// Represents a OneLake shortcut.
/// </summary>
public sealed class OneLakeShortcut
{
    public string? Path { get; set; }

    public string? Name { get; set; }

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    public OneLakeShortcutTarget? OneLake { get; set; }

    public AdlsGen2ShortcutTarget? AdlsGen2 { get; set; }

    public AmazonS3ShortcutTarget? AmazonS3 { get; set; }

    public GoogleCloudStorageShortcutTarget? GoogleCloudStorage { get; set; }

    public DataverseShortcutTarget? Dataverse { get; set; }

    public S3CompatibleShortcutTarget? S3Compatible { get; set; }

    public ExternalDataShareShortcutTarget? ExternalDataShare { get; set; }

    public AzureBlobStorageShortcutTarget? AzureBlobStorage { get; set; }

    public OneDriveSharePointShortcutTarget? OneDriveSharePoint { get; set; }
}

/// <summary>
/// OneLake shortcut target pointing to another OneLake location.
/// </summary>
public sealed class OneLakeShortcutTarget
{
    public string? WorkspaceId { get; set; }

    public string? ItemId { get; set; }

    public string? Path { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// ADLS Gen2 shortcut target.
/// </summary>
public sealed class AdlsGen2ShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }
}

/// <summary>
/// Amazon S3 shortcut target.
/// </summary>
public sealed class AmazonS3ShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }
}

/// <summary>
/// Google Cloud Storage shortcut target.
/// </summary>
public sealed class GoogleCloudStorageShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }
}

/// <summary>
/// Dataverse shortcut target.
/// </summary>
public sealed class DataverseShortcutTarget
{
    public string? EnvironmentDomain { get; set; }

    public string? DeltaLakeFolder { get; set; }

    public string? ConnectionId { get; set; }
}

/// <summary>
/// S3-compatible shortcut target.
/// </summary>
public sealed class S3CompatibleShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }

    public string? Bucket { get; set; }
}

/// <summary>
/// External data share shortcut target.
/// </summary>
public sealed class ExternalDataShareShortcutTarget
{
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Azure Blob Storage shortcut target.
/// </summary>
public sealed class AzureBlobStorageShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }
}

/// <summary>
/// OneDrive / SharePoint Online shortcut target.
/// </summary>
public sealed class OneDriveSharePointShortcutTarget
{
    public string? Location { get; set; }

    public string? Subpath { get; set; }

    public string? ConnectionId { get; set; }

    public bool? UpdateFabricItemSensitivity { get; set; }
}

/// <summary>
/// Response from the List Shortcuts API.
/// </summary>
public sealed class ShortcutListResponse
{
    public List<OneLakeShortcut>? Value { get; set; }

    public string? ContinuationToken { get; set; }

    public string? ContinuationUri { get; set; }
}

/// <summary>
/// Request body for the bulk create shortcuts API (POST /shortcuts/bulkCreate).
/// </summary>
public sealed class BulkCreateShortcutsRequest
{
    public List<CreateShortcutWithTransformRequest>? CreateShortcutRequests { get; set; }
}

/// <summary>
/// A single shortcut creation request (with optional transform).
/// </summary>
public sealed class CreateShortcutWithTransformRequest
{
    public string? Path { get; set; }

    public string? Name { get; set; }

    public ShortcutTarget? Target { get; set; }

    public CsvToDeltaTransform? Transform { get; set; }
}

/// <summary>
/// CSV-to-Delta transform definition.
/// </summary>
public sealed class CsvToDeltaTransform
{
    public string? Type { get; set; }

    public bool? IncludeSubfolders { get; set; }

    public CsvToDeltaTransformProperties? Properties { get; set; }
}

/// <summary>
/// Properties for the CSV-to-Delta transform.
/// </summary>
public sealed class CsvToDeltaTransformProperties
{
    public string? Delimiter { get; set; }

    public bool? SkipFilesWithErrors { get; set; }

    public bool? UseFirstRowAsHeader { get; set; }
}

/// <summary>
/// Response from POST /shortcuts/bulkCreate.
/// </summary>
public sealed class BulkCreateShortcutResponse
{
    public List<CreateShortcutResponse>? Value { get; set; }
}

/// <summary>
/// Per-shortcut result in a bulk create response.
/// </summary>
public sealed class CreateShortcutResponse
{
    public ShortcutRequestInfo? Request { get; set; }

    public OneLakeShortcut? Result { get; set; }

    public string? Status { get; set; }

    public ShortcutCreateError? Error { get; set; }
}

/// <summary>
/// Original name/path echoed back in a bulk create response item.
/// </summary>
public sealed class ShortcutRequestInfo
{
    public string? Name { get; set; }

    public string? Path { get; set; }
}

/// <summary>
/// Error details for a failed shortcut in a bulk create response.
/// </summary>
public sealed class ShortcutCreateError
{
    public string? ErrorCode { get; set; }

    public string? Message { get; set; }
}
