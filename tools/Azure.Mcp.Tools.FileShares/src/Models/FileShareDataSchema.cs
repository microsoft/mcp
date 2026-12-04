// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Data transfer object for File Share information.
/// </summary>
public sealed record FileShareDataSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Dictionary<string, string>? Tags = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] SystemDataSchema? SystemData = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] FileSharePropertiesSchema? Properties = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public FileShareDataSchema() : this(null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a FileShareDataSchema from a FileShareResource.
    /// </summary>
    public static FileShareDataSchema FromResource(FileShareResource resource)
    {
        var data = resource.Data;
        var props = data.Properties;

        return new FileShareDataSchema(
            data.Id.ToString(),
            data.Name,
            data.ResourceType.ToString(),
            data.Location.ToString(),
            new Dictionary<string, string>(data.Tags ?? new Dictionary<string, string>()),
            data.SystemData != null ? SystemDataSchema.FromSystemData(data.SystemData) : null,
            props != null ? new FileSharePropertiesSchema(
                props.MountName,
                props.HostName,
                props.MediaTier?.ToString(),
                props.Redundancy?.ToString(),
                props.Protocol?.ToString(),
                props.ProvisionedStorageInGiB,
                props.ProvisionedStorageNextAllowedDowngradeOn?.DateTime,
                props.ProvisionedIOPerSec,
                props.ProvisionedIOPerSecNextAllowedDowngradeOn?.DateTime,
                props.ProvisionedThroughputMiBPerSec,
                props.ProvisionedThroughputNextAllowedDowngradeOn?.DateTime,
                props.IncludedBurstIOPerSec,
                props.MaxBurstIOPerSecCredits,
                props.NfsProtocolProperties != null ? new NfsProtocolPropertiesSchema(props.NfsProtocolProperties.RootSquash?.ToString(), props.NfsProtocolProperties.EncryptionInTransitRequired?.ToString()) : null,
                props.PublicAccessAllowedSubnets?.Count > 0 ? new PublicAccessPropertiesSchema(props.PublicAccessAllowedSubnets.ToList()) : null,
                props.ProvisioningState?.ToString(),
                props.PublicNetworkAccess?.ToString(),
                props.PrivateEndpointConnections?.Select(pec => PrivateEndpointConnectionDataSchema.FromModel(pec)).ToList()
            ) : null
        );
    }
}

/// <summary>
/// Represents File Share properties schema.
/// </summary>
public sealed record FileSharePropertiesSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MountName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? HostName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MediaTier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Redundancy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Protocol = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedStorageGiB = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedStorageNextAllowedDowngrade = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedIOPerSec = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedIOPerSecNextAllowedDowngrade = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedThroughputMiBPerSec = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedThroughputNextAllowedDowngrade = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? IncludedBurstIOPerSec = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? MaxBurstIOPerSecCredits = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] NfsProtocolPropertiesSchema? NfsProtocolProperties = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] PublicAccessPropertiesSchema? PublicAccessProperties = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PublicNetworkAccess = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<PrivateEndpointConnectionDataSchema>? PrivateEndpointConnections = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public FileSharePropertiesSchema() : this(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null) { }
}

/// <summary>
/// Represents NFS protocol-specific properties schema.
/// </summary>
public sealed record NfsProtocolPropertiesSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RootSquash = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionInTransitRequired = null);

/// <summary>
/// Represents public access properties schema for a file share.
/// </summary>
public sealed record PublicAccessPropertiesSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? AllowedSubnets = null);
