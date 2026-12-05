// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmInstanceView(
    string Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PowerState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] VmAgentInfo? VmAgent,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<DiskInstanceView>? Disks,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<ExtensionInstanceView>? Extensions,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record VmAgentInfo(
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VmAgentVersion,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record DiskInstanceView(
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record ExtensionInstanceView(
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? TypeHandlerVersion,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<StatusInfo>? Statuses);

public sealed record StatusInfo(
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Code,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Level,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DisplayStatus,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Message,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? Time);
