// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmInstanceView(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("powerState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PowerState,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("vmAgent"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] VmAgentInfo? VmAgent,
    [property: JsonPropertyName("disks"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<DiskInstanceView>? Disks,
    [property: JsonPropertyName("extensions"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<ExtensionInstanceView>? Extensions,
    [property: JsonPropertyName("statuses"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record VmAgentInfo(
    [property: JsonPropertyName("vmAgentVersion"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VmAgentVersion,
    [property: JsonPropertyName("statuses"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record DiskInstanceView(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property: JsonPropertyName("statuses"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record ExtensionInstanceView(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property: JsonPropertyName("typeHandlerVersion"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? TypeHandlerVersion,
    [property: JsonPropertyName("statuses"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record StatusInfo(
    [property: JsonPropertyName("code"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Code,
    [property: JsonPropertyName("level"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Level,
    [property: JsonPropertyName("displayStatus"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DisplayStatus,
    [property: JsonPropertyName("message"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Message,
    [property: JsonPropertyName("time"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? Time);
