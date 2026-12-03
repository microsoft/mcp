// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Data transfer object for File Share information.
/// </summary>
public sealed record FileShareDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location = null,
    [property: JsonPropertyName("tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] Dictionary<string, string>? Tags = null,
    [property: JsonPropertyName("systemData"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] SystemDataSchema? SystemData = null,
    [property: JsonPropertyName("properties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] FileSharePropertiesSchema? Properties = null)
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
    [property: JsonPropertyName("mountName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MountName = null,
    [property: JsonPropertyName("hostName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? HostName = null,
    [property: JsonPropertyName("mediaTier"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MediaTier = null,
    [property: JsonPropertyName("redundancy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Redundancy = null,
    [property: JsonPropertyName("protocol"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Protocol = null,
    [property: JsonPropertyName("provisionedStorageGiB"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedStorageGiB = null,
    [property: JsonPropertyName("provisionedStorageNextAllowedDowngrade"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedStorageNextAllowedDowngrade = null,
    [property: JsonPropertyName("provisionedIOPerSec"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedIOPerSec = null,
    [property: JsonPropertyName("provisionedIOPerSecNextAllowedDowngrade"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedIOPerSecNextAllowedDowngrade = null,
    [property: JsonPropertyName("provisionedThroughputMiBPerSec"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ProvisionedThroughputMiBPerSec = null,
    [property: JsonPropertyName("provisionedThroughputNextAllowedDowngrade"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? ProvisionedThroughputNextAllowedDowngrade = null,
    [property: JsonPropertyName("includedBurstIOPerSec"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? IncludedBurstIOPerSec = null,
    [property: JsonPropertyName("maxBurstIOPerSecCredits"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? MaxBurstIOPerSecCredits = null,
    [property: JsonPropertyName("nfsProtocolProperties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] NfsProtocolPropertiesSchema? NfsProtocolProperties = null,
    [property: JsonPropertyName("publicAccessProperties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] PublicAccessPropertiesSchema? PublicAccessProperties = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonPropertyName("publicNetworkAccess"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PublicNetworkAccess = null,
    [property: JsonPropertyName("privateEndpointConnections"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<PrivateEndpointConnectionDataSchema>? PrivateEndpointConnections = null)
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
    [property: JsonPropertyName("rootSquash"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RootSquash = null,
    [property: JsonPropertyName("encryptionInTransitRequired"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionInTransitRequired = null);

/// <summary>
/// Represents public access properties schema for a file share.
/// </summary>
public sealed record PublicAccessPropertiesSchema(
    [property: JsonPropertyName("allowedSubnets"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? AllowedSubnets = null);
