// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Cloud Endpoint information.
/// </summary>
public sealed record CloudEndpointDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("storageAccountResourceId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StorageAccountResourceId = null,
    [property: JsonPropertyName("azureFileShareName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? AzureFileShareName = null,
    [property: JsonPropertyName("storageAccountTenantId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StorageAccountTenantId = null,
    [property: JsonPropertyName("partnershipId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PartnershipId = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonPropertyName("lastOperationName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null,
    [property: JsonPropertyName("lastWorkflowId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonPropertyName("friendlyName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FriendlyName = null,
    [property: JsonPropertyName("changeEnumerationStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ChangeEnumerationStatus = null,
    [property: JsonPropertyName("changeEnumerationIntervalDays"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ChangeEnumerationIntervalDays = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public CloudEndpointDataSchema() : this(null, null, null, null, null, null, null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a CloudEndpointDataSchema from a CloudEndpointResource.
    /// </summary>
    public static CloudEndpointDataSchema FromResource(CloudEndpointResource resource)
    {
        var data = resource.Data;
        return new CloudEndpointDataSchema(
            data.Id.ToString(),
            data.Name,
            data.ResourceType.ToString(),
            data.StorageAccountResourceId?.ToString(),
            data.AzureFileShareName,
            data.StorageAccountTenantId.HasValue ? data.StorageAccountTenantId.ToString() : default,
            data.PartnershipId?.ToString(),
            data.ProvisioningState,
            data.LastOperationName,
            data.LastWorkflowId,
            data.FriendlyName,
            data.ChangeEnumerationStatus?.ToString(),
            data.ChangeEnumerationIntervalDays
        );
    }
}
