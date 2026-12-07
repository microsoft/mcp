// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Lightweight projection of FileShare data with commonly useful metadata.
/// </summary>
public sealed record FileShareInfo(
#pragma warning disable MSMCPJSON006 // Existing JSON contract; remove when migrated.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
#pragma warning restore MSMCPJSON006
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroup,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MountName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? HostName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MediaTier,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Redundancy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Protocol,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedStorageInGiB,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedIOPerSec,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedThroughputMiBPerSec,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PublicNetworkAccess)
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
