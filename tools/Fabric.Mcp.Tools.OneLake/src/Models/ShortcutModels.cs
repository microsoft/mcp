// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>
/// Represents a OneLake shortcut.
/// </summary>
public sealed class OneLakeShortcut
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeShortcutTarget? OneLake { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AdlsGen2ShortcutTarget? AdlsGen2 { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AmazonS3ShortcutTarget? AmazonS3 { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public GoogleCloudStorageShortcutTarget? GoogleCloudStorage { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DataverseShortcutTarget? Dataverse { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public S3CompatibleShortcutTarget? S3Compatible { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ExternalDataShareShortcutTarget? ExternalDataShare { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AzureBlobStorageShortcutTarget? AzureBlobStorage { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneDriveSharePointShortcutTarget? OneDriveSharePoint { get; set; }
}

/// <summary>
/// OneLake shortcut target pointing to another OneLake location.
/// </summary>
public sealed class OneLakeShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspaceId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ItemId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// ADLS Gen2 shortcut target.
/// </summary>
public sealed class AdlsGen2ShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Amazon S3 shortcut target.
/// </summary>
public sealed class AmazonS3ShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Google Cloud Storage shortcut target.
/// </summary>
public sealed class GoogleCloudStorageShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Dataverse shortcut target.
/// </summary>
public sealed class DataverseShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EnvironmentDomain { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DeltaLakeFolder { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// S3-compatible shortcut target.
/// </summary>
public sealed class S3CompatibleShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Bucket { get; set; }
}

/// <summary>
/// External data share shortcut target.
/// </summary>
public sealed class ExternalDataShareShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// Azure Blob Storage shortcut target.
/// </summary>
public sealed class AzureBlobStorageShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }
}

/// <summary>
/// OneDrive / SharePoint Online shortcut target.
/// </summary>
public sealed class OneDriveSharePointShortcutTarget
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Subpath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ConnectionId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? UpdateFabricItemSensitivity { get; set; }
}

/// <summary>
/// Response from the List Shortcuts API.
/// </summary>
public sealed class ShortcutListResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<OneLakeShortcut>? Value { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationToken { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ContinuationUri { get; set; }
}

/// <summary>
/// Request body for the bulk create shortcuts API (POST /shortcuts/bulkCreate).
/// </summary>
public sealed class BulkCreateShortcutsRequest
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<CreateShortcutWithTransformRequest>? CreateShortcutRequests { get; set; }
}

/// <summary>
/// A single shortcut creation request (with optional transform).
/// </summary>
public sealed class CreateShortcutWithTransformRequest
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutTarget? Target { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsvToDeltaTransform? Transform { get; set; }
}

/// <summary>
/// CSV-to-Delta transform definition.
/// </summary>
public sealed class CsvToDeltaTransform
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IncludeSubfolders { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public CsvToDeltaTransformProperties? Properties { get; set; }
}

/// <summary>
/// Properties for the CSV-to-Delta transform.
/// </summary>
public sealed class CsvToDeltaTransformProperties
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Delimiter { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? SkipFilesWithErrors { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? UseFirstRowAsHeader { get; set; }
}

/// <summary>
/// Response from POST /shortcuts/bulkCreate.
/// </summary>
public sealed class BulkCreateShortcutResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<CreateShortcutResponse>? Value { get; set; }
}

/// <summary>
/// Per-shortcut result in a bulk create response.
/// </summary>
public sealed class CreateShortcutResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutRequestInfo? Request { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeShortcut? Result { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ShortcutCreateError? Error { get; set; }
}

/// <summary>
/// Original name/path echoed back in a bulk create response item.
/// </summary>
public sealed class ShortcutRequestInfo
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Path { get; set; }
}

/// <summary>
/// Error details for a failed shortcut in a bulk create response.
/// </summary>
public sealed class ShortcutCreateError
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ErrorCode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Message { get; set; }
}
