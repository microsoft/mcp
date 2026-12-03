// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmssInfo(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("sku"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] VmssSkuInfo? Sku,
    [property: JsonPropertyName("capacity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Capacity,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("upgradePolicy"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UpgradePolicy,
    [property: JsonPropertyName("overprovision"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Overprovision,
    [property: JsonPropertyName("zones"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string>? Zones,
    [property: JsonPropertyName("tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyDictionary<string, string>? Tags);

public sealed record VmssSkuInfo(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property: JsonPropertyName("tier"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Tier,
    [property: JsonPropertyName("capacity"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Capacity);
