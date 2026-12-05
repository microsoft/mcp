// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ManagedLustre.Models;

public sealed record LustreFileSystem(
    string? Name,
    string? Id,
    string? ResourceGroupName,
    string? SubscriptionId,
    string? Location,
    string? ProvisioningState,
    string? State,
    string? MgsAddress,
    string? SkuTier,
    long? StorageCapacityTiB,
    string? MaintenanceDay,
    string? MaintenanceTime,
    string? SubnetId,
    string? HsmDataContainer,
    string? HsmLogContainer,
    string? RootSquashMode,
    string? NoSquashNidList,
    long? SquashUid,
    long? SquashGid
);
