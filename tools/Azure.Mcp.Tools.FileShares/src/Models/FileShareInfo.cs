// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Lightweight projection of FileShare data with commonly useful metadata.
/// </summary>
public sealed record FileShareInfo(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Id,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("resourceGroup"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroup,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("mountName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MountName,
    [property: JsonPropertyName("hostName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? HostName,
    [property: JsonPropertyName("mediaTier"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MediaTier,
    [property: JsonPropertyName("redundancy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Redundancy,
    [property: JsonPropertyName("protocol"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Protocol,
    [property: JsonPropertyName("provisionedStorageInGiB"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedStorageInGiB,
    [property: JsonPropertyName("provisionedIOPerSec"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedIOPerSec,
    [property: JsonPropertyName("provisionedThroughputMiBPerSec"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedThroughputMiBPerSec,
    [property: JsonPropertyName("publicNetworkAccess"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PublicNetworkAccess)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public FileShareInfo() : this(string.Empty, string.Empty, null, null, null, null, null, null, null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a FileShareInfo from a FileShareResource.
    /// </summary>
    public static FileShareInfo FromResource(FileShareResource resource)
    {
        var data = resource.Data;
        var resourceGroup = Azure.Core.ResourceIdentifier.Parse(data.Id.ToString()).ResourceGroupName;
        var props = data.Properties;

        return new FileShareInfo(
            Id: data.Id.ToString(),
            Name: data.Name,
            Location: data.Location.ToString(),
            ResourceGroup: resourceGroup,
            Type: data.ResourceType.ToString(),
            ProvisioningState: props?.ProvisioningState?.ToString(),
            MountName: props?.MountName,
            HostName: props?.HostName,
            MediaTier: props?.MediaTier?.ToString(),
            Redundancy: props?.Redundancy?.ToString(),
            Protocol: props?.Protocol?.ToString(),
            ProvisionedStorageInGiB: props?.ProvisionedStorageInGiB,
            ProvisionedIOPerSec: props?.ProvisionedIOPerSec,
            ProvisionedThroughputMiBPerSec: props?.ProvisionedThroughputMiBPerSec,
            PublicNetworkAccess: props?.PublicNetworkAccess?.ToString()
        );
    }
}
