// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.StorageSync.Commands.CloudEndpoint;
using Azure.Mcp.Tools.StorageSync.Commands.RegisteredServer;
using Azure.Mcp.Tools.StorageSync.Commands.ServerEndpoint;
using Azure.Mcp.Tools.StorageSync.Commands.StorageSyncService;
using Azure.Mcp.Tools.StorageSync.Commands.SyncGroup;
using Azure.Mcp.Tools.StorageSync.Models;

namespace Azure.Mcp.Tools.StorageSync;

/// <summary>
/// JSON serialization context for Storage Sync commands.
/// Required for AOT (Ahead-of-Time) compilation support.
/// </summary>
[JsonSerializable(typeof(CloudEndpointCreateCommand.CloudEndpointCreateCommandResult))]
[JsonSerializable(typeof(CloudEndpointDeleteCommand.CloudEndpointDeleteCommandResult))]
[JsonSerializable(typeof(CloudEndpointGetCommand.CloudEndpointGetCommandResult))]
[JsonSerializable(typeof(CloudEndpointTriggerChangeDetectionCommand.CloudEndpointTriggerChangeDetectionCommandResult))]
[JsonSerializable(typeof(CloudEndpointUpdateCommand.CloudEndpointUpdateCommandResult))]
[JsonSerializable(typeof(RegisteredServerGetCommand.RegisteredServerGetCommandResult))]
[JsonSerializable(typeof(RegisteredServerUnregisterCommand.RegisteredServerUnregisterCommandResult))]
[JsonSerializable(typeof(RegisteredServerUpdateCommand.RegisteredServerUpdateCommandResult))]
[JsonSerializable(typeof(ServerEndpointCloudTieringSchema))]
[JsonSerializable(typeof(ServerEndpointCreateCommand.ServerEndpointCreateCommandResult))]
[JsonSerializable(typeof(ServerEndpointDeleteCommand.ServerEndpointDeleteCommandResult))]
[JsonSerializable(typeof(ServerEndpointFilesNotSyncingErrorSchema))]
[JsonSerializable(typeof(ServerEndpointGetCommand.ServerEndpointGetCommandResult))]
[JsonSerializable(typeof(ServerEndpointOfflineDataTransferSchema))]
[JsonSerializable(typeof(ServerEndpointRecallErrorSchema))]
[JsonSerializable(typeof(ServerEndpointRecallStatusSchema))]
[JsonSerializable(typeof(ServerEndpointSyncActivityStatusSchema))]
[JsonSerializable(typeof(ServerEndpointSyncPoliciesSchema))]
[JsonSerializable(typeof(ServerEndpointSyncSessionStatusSchema))]
[JsonSerializable(typeof(ServerEndpointSyncStatusSchema))]
[JsonSerializable(typeof(ServerEndpointUpdateCommand.ServerEndpointUpdateCommandResult))]
[JsonSerializable(typeof(StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult))]
[JsonSerializable(typeof(StorageSyncServiceDeleteCommand.StorageSyncServiceDeleteCommandResult))]
[JsonSerializable(typeof(StorageSyncServiceGetCommand.StorageSyncServiceGetCommandResult))]
[JsonSerializable(typeof(StorageSyncServiceIdentitySchema))]
[JsonSerializable(typeof(StorageSyncServicePropertiesSchema))]
[JsonSerializable(typeof(StorageSyncServiceUpdateCommand.StorageSyncServiceUpdateCommandResult))]
[JsonSerializable(typeof(SyncGroupCreateCommand.SyncGroupCreateCommandResult))]
[JsonSerializable(typeof(SyncGroupDeleteCommand.SyncGroupDeleteCommandResult))]
[JsonSerializable(typeof(SyncGroupGetCommand.SyncGroupGetCommandResult))]
// Result properties opt out of null omission to preserve the existing wire contract.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class StorageSyncJsonContext : JsonSerializerContext;
