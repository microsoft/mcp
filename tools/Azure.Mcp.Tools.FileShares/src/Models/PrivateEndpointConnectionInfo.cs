// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Lightweight projection of Private Endpoint Connection data.
/// </summary>
public sealed record PrivateEndpointConnectionInfo(
#pragma warning disable MSMCPJSON006 // Existing JSON contract; remove when migrated.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
#pragma warning restore MSMCPJSON006
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PrivateEndpointId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ConnectionState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ConnectionStateDescription,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? GroupIds)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public PrivateEndpointConnectionInfo() : this(string.Empty, string.Empty, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a PrivateEndpointConnectionInfo from a FileSharePrivateEndpointConnectionResource.
    /// </summary>
    public static PrivateEndpointConnectionInfo FromResource(FileSharePrivateEndpointConnectionResource resource)
    {
        var data = resource.Data;
        var props = data.Properties;

        return new PrivateEndpointConnectionInfo(
            Id: data.Id.ToString(),
            Name: data.Name,
            Type: data.ResourceType.ToString(),
            PrivateEndpointId: props?.PrivateEndpointId?.ToString(),
            ConnectionState: props?.PrivateLinkServiceConnectionState?.Status?.ToString(),
            ConnectionStateDescription: props?.PrivateLinkServiceConnectionState?.Description,
            ProvisioningState: props?.ProvisioningState?.ToString(),
            GroupIds: props?.GroupIds?.ToList()
        );
    }
}
