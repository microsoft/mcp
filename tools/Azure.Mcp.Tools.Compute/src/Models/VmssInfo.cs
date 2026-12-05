// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmssInfo(
    string Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] VmssSkuInfo? Sku,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Capacity,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UpgradePolicy,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Overprovision,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string>? Zones,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyDictionary<string, string>? Tags);

public sealed record VmssSkuInfo(
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Tier,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Capacity);
