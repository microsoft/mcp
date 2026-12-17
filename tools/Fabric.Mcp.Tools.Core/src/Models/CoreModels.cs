// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Core.Models;


/// <summary>
/// Represents a Fabric item (Lakehouse, Notebook, etc.)
/// </summary>
public class FabricItem
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Type { get; set; } = string.Empty;

    public string WorkspaceId { get; set; } = string.Empty;

    public object? Definition { get; set; }

    public DateTime? CreatedDate { get; set; }

    public DateTime? LastModifiedDate { get; set; }
}

/// <summary>
/// Request model for creating a Fabric item
/// </summary>
public class CreateItemRequest
{
    public string DisplayName { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string? Description { get; set; }

    public FabricItemDefinition? Definition { get; set; }

    public Guid? FolderId { get; set; }

    public JsonElement? CreationPayload { get; set; }

    public JsonElement? Options { get; set; }

    public FabricSensitivityLabelSettings? SensitivityLabelSettings { get; set; }
}

/// <summary>
/// Request model for searching the OneLake catalog.
/// Maps to the body of POST /v1/catalog/search.
/// </summary>
public class CatalogSearchRequest
{
    public string? Search { get; set; }

    public string? Filter { get; set; }

    public int? PageSize { get; set; }

    public string? ContinuationToken { get; set; }
}

/// <summary>
/// Response model for a OneLake catalog search.
/// </summary>
public class CatalogSearchResponse
{
    public List<CatalogEntry> Value { get; set; } = [];

    public string? ContinuationToken { get; set; }
}

/// <summary>
/// A discoverable metadata representation of a Fabric entity returned by catalog search.
/// </summary>
public class CatalogEntry
{
    public string Id { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string CatalogEntryType { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public CatalogEntryHierarchy? Hierarchy { get; set; }
}

/// <summary>
/// The immediate ancestors of a catalog entry in Fabric's data architecture.
/// </summary>
public class CatalogEntryHierarchy
{
    public CatalogWorkspace? Workspace { get; set; }
}

/// <summary>
/// The workspace that a catalog entry belongs to.
/// </summary>
public class CatalogWorkspace
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;
}


/// <summary>
/// Configuration and constants for Fabric API endpoints
/// </summary>
public static class FabricEndpoints
{
    public const string FabricApiBaseUrl = "https://api.fabric.microsoft.com/v1";
    public const string FabricScope = "https://api.fabric.microsoft.com/.default";

    public static readonly string[] FabricScopes = [FabricScope];

    public static string GetFabricApiBaseUrl() => FabricApiBaseUrl;

    public static string GetFabricScope() => FabricScope;
}
