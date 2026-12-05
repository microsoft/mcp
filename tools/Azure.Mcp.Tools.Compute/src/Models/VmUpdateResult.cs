// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmUpdateResult(
    string Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VmSize,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PowerState,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? OsType,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LicenseType,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string>? Zones,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyDictionary<string, string>? Tags);
