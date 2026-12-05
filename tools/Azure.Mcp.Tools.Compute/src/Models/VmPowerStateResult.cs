// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmPowerStateResult(
    string Name,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    string ResourceGroup,
    string PowerAction,
    string Message,
    bool Completed,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StatusUri = null);
