// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>GET /workspaces/{id}/onelake/settings response (swagger: GetOneLakeSettingsResponse).</summary>
public sealed class OneLakeSettings
{
    [JsonPropertyName("diagnostics")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public OneLakeDiagnosticSettings? Diagnostics { get; set; }

    /// <summary>Swagger field is plural "immutabilityPolicies" and is an array.</summary>
    [JsonPropertyName("immutabilityPolicies")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<ImmutabilityPolicy>? ImmutabilityPolicies { get; set; }

    [JsonPropertyName("lifecycle")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public LifecycleSettings? Lifecycle { get; set; }
}

/// <summary>
/// Body of POST /onelake/settings/modifyDiagnostics AND the diagnostics block in GET.
/// Swagger: OneLakeDiagnosticSettings.
/// </summary>
public sealed class OneLakeDiagnosticSettings
{
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; }

    /// <summary>Required when Status == Enabled; omitted when Disabled.</summary>
    [JsonPropertyName("destination")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LakehouseDiagnosticDestination? Destination { get; set; }
}

/// <summary>
/// Swagger: LakehouseOneLakeDiagnosticSettingsDestination (discriminator type="Lakehouse").
/// Single-variant today — promote to polymorphic when Fabric adds another destination type.
/// </summary>
public sealed class LakehouseDiagnosticDestination
{
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = "Lakehouse";

    [JsonPropertyName("lakehouse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ItemReferenceById? Lakehouse { get; set; }
}

/// <summary>Swagger: ItemReferenceById (discriminator referenceType="ById").</summary>
public sealed class ItemReferenceById
{
    [JsonPropertyName("referenceType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string ReferenceType { get; set; } = "ById";

    [JsonPropertyName("itemId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ItemId { get; set; }

    [JsonPropertyName("workspaceId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorkspaceId { get; set; }
}

/// <summary>
/// Body of POST /onelake/settings/modifyImmutabilityPolicy AND items in GET response.
/// Swagger: ImmutabilityPolicyRequest / ImmutabilityPolicy.
/// </summary>
public sealed class ImmutabilityPolicy
{
    [JsonPropertyName("scope")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Scope { get; set; }

    [JsonPropertyName("retentionDays")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? RetentionDays { get; set; }
}

/// <summary>Lifecycle management settings for a workspace.</summary>
public sealed class LifecycleSettings
{
    [JsonPropertyName("defaultTier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DefaultTier { get; set; }

    [JsonPropertyName("policy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Policy { get; set; }
}
