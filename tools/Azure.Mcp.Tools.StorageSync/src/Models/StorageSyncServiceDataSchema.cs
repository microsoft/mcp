// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Storage Sync service information.
/// </summary>
public sealed record StorageSyncServiceDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location = null,
    [property: JsonPropertyName("tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] Dictionary<string, string>? Tags = null,
    [property: JsonPropertyName("identity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] StorageSyncServiceIdentitySchema? Identity = null,
    [property: JsonPropertyName("properties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] StorageSyncServicePropertiesSchema? Properties = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public StorageSyncServiceDataSchema() : this(null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a StorageSyncServiceDataSchema from a StorageSyncServiceResource.
    /// </summary>
    public static StorageSyncServiceDataSchema FromResource(StorageSyncServiceResource resource)
    {
        var data = resource.Data;
        return new StorageSyncServiceDataSchema(
            data.Id.ToString(),
            data.Name,
            data.ResourceType.ToString(),
            data.Location.ToString(),
            new Dictionary<string, string>(data.Tags ?? new Dictionary<string, string>()),
            data.Identity != null ? StorageSyncServiceIdentitySchema.FromManagedServiceIdentity(data.Identity) : null,
            new StorageSyncServicePropertiesSchema(
                data.IncomingTrafficPolicy?.ToString(),
                data.StorageSyncServiceStatus,
                data.StorageSyncServiceUid?.ToString(),
                data.ProvisioningState,
                data.UseIdentity,
                data.LastWorkflowId,
                data.LastOperationName
            )
        );
    }
}

/// <summary>
/// Storage Sync service identity.
/// </summary>
public sealed record StorageSyncServiceIdentitySchema(
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("principalId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PrincipalId = null,
    [property: JsonPropertyName("tenantId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? TenantId = null)
{
    /// <summary>
    /// Creates a StorageSyncServiceIdentitySchema from a ManagedServiceIdentity.
    /// </summary>
    public static StorageSyncServiceIdentitySchema FromManagedServiceIdentity(Azure.ResourceManager.Models.ManagedServiceIdentity identity)
    {
        return new StorageSyncServiceIdentitySchema(
            identity.ManagedServiceIdentityType.ToString(),
            identity.PrincipalId?.ToString(),
            identity.TenantId?.ToString()
        );
    }
}

/// <summary>
/// Storage Sync service properties.
/// </summary>
public sealed record StorageSyncServicePropertiesSchema(
    [property: JsonPropertyName("incomingTrafficPolicy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? IncomingTrafficPolicy = null,
    [property: JsonPropertyName("storageSyncServiceStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? StorageSyncServiceStatus = null,
    [property: JsonPropertyName("storageSyncServiceUid"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StorageSyncServiceUid = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonPropertyName("useIdentity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? UseIdentity = null,
    [property: JsonPropertyName("lastWorkflowId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonPropertyName("lastOperationName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null)
{
}
