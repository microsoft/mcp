// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Storage Sync service information.
/// </summary>
public sealed record StorageSyncServiceDataSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Dictionary<string, string>? Tags = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] StorageSyncServiceIdentitySchema? Identity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] StorageSyncServicePropertiesSchema? Properties = null)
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PrincipalId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? TenantId = null)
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? IncomingTrafficPolicy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? StorageSyncServiceStatus = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StorageSyncServiceUid = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? UseIdentity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null)
{
}
