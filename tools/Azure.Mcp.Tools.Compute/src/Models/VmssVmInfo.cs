// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmssVmInfo(
    [property: JsonPropertyName("instanceId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string InstanceId,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("vmSize"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VmSize,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("osType"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? OsType,
    [property: JsonPropertyName("zones"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string>? Zones,
    [property: JsonPropertyName("tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyDictionary<string, string>? Tags);
