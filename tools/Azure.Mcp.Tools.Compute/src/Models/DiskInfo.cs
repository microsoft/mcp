// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

/// <summary>
/// Represents an Azure Managed Disk.
/// </summary>
public class DiskInfo
{
    /// <summary>
    /// Gets or sets the name of the disk.
    /// </summary>
    [JsonPropertyName("Name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the resource ID of the disk.
    /// </summary>
    [JsonPropertyName("Id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    /// <summary>
    /// Gets or sets the resource group containing the disk.
    /// </summary>
    [JsonPropertyName("ResourceGroup")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ResourceGroup { get; set; }

    /// <summary>
    /// Gets or sets the location of the disk.
    /// </summary>
    [JsonPropertyName("Location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    /// <summary>
    /// Gets or sets the SKU name (e.g., Premium_LRS, Standard_LRS).
    /// </summary>
    [JsonPropertyName("SkuName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SkuName { get; set; }

    /// <summary>
    /// Gets or sets the SKU tier.
    /// </summary>
    [JsonPropertyName("SkuTier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SkuTier { get; set; }

    /// <summary>
    /// Gets or sets the size of the disk in GB.
    /// </summary>
    [JsonPropertyName("DiskSizeGB")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? DiskSizeGB { get; set; }

    /// <summary>
    /// Gets or sets the disk state (e.g., Attached, Unattached).
    /// </summary>
    [JsonPropertyName("DiskState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DiskState { get; set; }

    /// <summary>
    /// Gets or sets the creation timestamp.
    /// </summary>
    [JsonPropertyName("TimeCreated")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? TimeCreated { get; set; }

    /// <summary>
    /// Gets or sets the OS type (Windows or Linux) if this is an OS disk.
    /// </summary>
    [JsonPropertyName("OSType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? OSType { get; set; }

    /// <summary>
    /// Gets or sets the provisioning state.
    /// </summary>
    [JsonPropertyName("ProvisioningState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProvisioningState { get; set; }

    /// <summary>
    /// Gets or sets the tags associated with the disk.
    /// </summary>
    [JsonPropertyName("Tags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Dictionary<string, string>? Tags { get; set; }
}
