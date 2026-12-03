// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.StorageSync;

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Data transfer object for Registered Server information.
/// </summary>
public sealed record RegisteredServerDataSchema(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonPropertyName("serverName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerName = null,
    [property: JsonPropertyName("serverOsVersion"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerOSVersion = null,
    [property: JsonPropertyName("agentVersion"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? AgentVersion = null,
    [property: JsonPropertyName("agentVersionStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? AgentVersionStatus = null,
    [property: JsonPropertyName("agentVersionExpireOn"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? AgentVersionExpireOn = null,
    [property: JsonPropertyName("serverManagementErrorCode"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? ServerManagementErrorCode = null,
    [property: JsonPropertyName("lastHeartbeat"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastHeartbeat = null,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState = null,
    [property: JsonPropertyName("serverRole"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerRole = null,
    [property: JsonPropertyName("clusterId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClusterId = null,
    [property: JsonPropertyName("clusterName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClusterName = null,
    [property: JsonPropertyName("serverId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerId = null,
    [property: JsonPropertyName("storageSyncServiceUid"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StorageSyncServiceUid = null,
    [property: JsonPropertyName("lastWorkflowId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastWorkflowId = null,
    [property: JsonPropertyName("lastOperationName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastOperationName = null,
    [property: JsonPropertyName("discoveryEndpointUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DiscoveryEndpointUri = null,
    [property: JsonPropertyName("resourceLocation"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceLocation = null,
    [property: JsonPropertyName("serviceLocation"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServiceLocation = null,
    [property: JsonPropertyName("friendlyName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FriendlyName = null,
    [property: JsonPropertyName("managementEndpointUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ManagementEndpointUri = null,
    [property: JsonPropertyName("monitoringEndpointUri"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MonitoringEndpointUri = null,
    [property: JsonPropertyName("monitoringConfiguration"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MonitoringConfiguration = null,
    [property: JsonPropertyName("serverCertificate"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ServerCertificate = null,
    [property: JsonPropertyName("applicationId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ApplicationId = null,
    [property: JsonPropertyName("useIdentity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? UseIdentity = null,
    [property: JsonPropertyName("latestApplicationId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LatestApplicationId = null,
    [property: JsonPropertyName("activeAuthType"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ActiveAuthType = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public RegisteredServerDataSchema() : this(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a RegisteredServerDataSchema from a StorageSyncRegisteredServerResource.
    /// </summary>
    public static RegisteredServerDataSchema FromResource(StorageSyncRegisteredServerResource resource)
    {
        var data = resource.Data;
        return new RegisteredServerDataSchema(
            data.Id.ToString(),
            data.Name,
            data.ResourceType.ToString(),
            data.ServerName,
            data.ServerOSVersion,
            data.AgentVersion,
            data.AgentVersionStatus?.ToString(),
            data.AgentVersionExpireOn,
            data.ServerManagementErrorCode,
            data.LastHeartbeat,
            data.ProvisioningState,
            data.ServerRole,
            data.ClusterId?.ToString(),
            data.ClusterName,
            data.ServerId?.ToString(),
            data.StorageSyncServiceUid?.ToString(),
            data.LastWorkflowId,
            data.LastOperationName,
            data.DiscoveryEndpointUri?.ToString(),
            data.ResourceLocation?.ToString(),
            data.ServiceLocation?.ToString(),
            data.FriendlyName,
            data.ManagementEndpointUri?.ToString(),
            data.MonitoringEndpointUri?.ToString(),
            data.MonitoringConfiguration,
            data.ServerCertificate?.ToString(),
            data.ApplicationId?.ToString(),
            data.UseIdentity,
            data.LatestApplicationId?.ToString(),
            data.ActiveAuthType?.ToString()
        );
    }
}
