// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Lightweight projection of Private Endpoint Connection data.
/// </summary>
public sealed record PrivateEndpointConnectionInfo(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Id,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property: JsonPropertyName("privateEndpointId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PrivateEndpointId,
    [property: JsonPropertyName("connectionState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ConnectionState,
    [property: JsonPropertyName("connectionStateDescription"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ConnectionStateDescription,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("groupIds"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? GroupIds)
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
