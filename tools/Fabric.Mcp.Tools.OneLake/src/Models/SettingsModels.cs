// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>GET /workspaces/{id}/onelake/settings response (swagger: GetOneLakeSettingsResponse).</summary>
public sealed class OneLakeSettings
{
    public OneLakeDiagnosticSettings? Diagnostics { get; set; }

    /// <summary>Swagger field is plural "immutabilityPolicies" and is an array.</summary>
    public List<ImmutabilityPolicy>? ImmutabilityPolicies { get; set; }

    public LifecycleSettings? Lifecycle { get; set; }
}

/// <summary>
/// Body of POST /onelake/settings/modifyDiagnostics AND the diagnostics block in GET.
/// Swagger: OneLakeDiagnosticSettings.
/// </summary>
public sealed class OneLakeDiagnosticSettings
{
    public string? Status { get; set; }

    /// <summary>Required when Status == Enabled; omitted when Disabled.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LakehouseDiagnosticDestination? Destination { get; set; }
}

/// <summary>
/// Swagger: LakehouseOneLakeDiagnosticSettingsDestination (discriminator type="Lakehouse").
/// Single-variant today — promote to polymorphic when Fabric adds another destination type.
/// </summary>
public sealed class LakehouseDiagnosticDestination
{
    public string Type { get; set; } = "Lakehouse";

    public ItemReferenceById? Lakehouse { get; set; }
}

/// <summary>Swagger: ItemReferenceById (discriminator referenceType="ById").</summary>
public sealed class ItemReferenceById
{
    public string ReferenceType { get; set; } = "ById";

    public string? ItemId { get; set; }

    public string? WorkspaceId { get; set; }
}

/// <summary>
/// Body of POST /onelake/settings/modifyImmutabilityPolicy AND items in GET response.
/// Swagger: ImmutabilityPolicyRequest / ImmutabilityPolicy.
/// </summary>
public sealed class ImmutabilityPolicy
{
    public string? Scope { get; set; }

    public int? RetentionDays { get; set; }
}

/// <summary>Lifecycle management settings for a workspace.</summary>
public sealed class LifecycleSettings
{
    public string? DefaultTier { get; set; }

    public string? Policy { get; set; }
}
