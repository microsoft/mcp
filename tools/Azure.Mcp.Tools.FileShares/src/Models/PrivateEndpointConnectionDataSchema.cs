// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Data transfer object for private endpoint connection information.
/// </summary>
public sealed record PrivateEndpointConnectionDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("systemData"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] SystemDataSchema? SystemData = null,
    [property: JsonPropertyName("properties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] PrivateEndpointConnectionPropertiesSchema? Properties = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public PrivateEndpointConnectionDataSchema() : this(null, null, null, null, null) { }

    /// <summary>
    /// Creates a PrivateEndpointConnectionDataSchema from a FileSharePrivateEndpointConnectionData.
    /// </summary>
    public static PrivateEndpointConnectionDataSchema FromModel(FileSharePrivateEndpointConnectionData connection)
    {
        var props = connection.Properties;

        return new PrivateEndpointConnectionDataSchema(
            connection.Id?.ToString(),
            connection.Name,
            connection.ResourceType.ToString(),
            connection.SystemData != null ? SystemDataSchema.FromSystemData(connection.SystemData) : null,
            props != null ? new PrivateEndpointConnectionPropertiesSchema(
                null,
                props.GroupIds?.ToList(),
                props.PrivateLinkServiceConnectionState != null ? new PrivateLinkServiceConnectionStateSchema(
                    props.PrivateLinkServiceConnectionState.Status?.ToString(),
                    props.PrivateLinkServiceConnectionState.Description,
                    props.PrivateLinkServiceConnectionState.ActionsRequired
                ) : null,
                props.ProvisioningState?.ToString()
            ) : null
        );
    }
}

/// <summary>
/// Properties of a private endpoint connection schema.
/// </summary>
public sealed record PrivateEndpointConnectionPropertiesSchema(
    [property: JsonPropertyName("privateEndpoint"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] PrivateEndpointSchema? PrivateEndpoint = null,
    [property: JsonPropertyName("groupIds"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? GroupIds = null,
    [property: JsonPropertyName("privateLinkServiceConnectionState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] PrivateLinkServiceConnectionStateSchema? PrivateLinkServiceConnectionState = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public PrivateEndpointConnectionPropertiesSchema() : this(null, null, null, null) { }
}

/// <summary>
/// Represents a private endpoint resource schema.
/// </summary>
public sealed record PrivateEndpointSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null);

/// <summary>
/// State of the connection between service consumer and provider schema.
/// </summary>
public sealed record PrivateLinkServiceConnectionStateSchema(
    [property: JsonPropertyName("status"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status = null,
    [property: JsonPropertyName("description"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Description = null,
    [property: JsonPropertyName("actionsRequired"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ActionsRequired = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public PrivateLinkServiceConnectionStateSchema() : this(null, null, null) { }
}
