// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.SignalR.Models;

/// <summary>
/// Represents the SKU configuration for a SignalR service.
/// </summary>
public sealed class Sku
{
    /// <summary> The capacity (unit count) for the SKU. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Capacity { get; set; }

    /// <summary> The SKU name. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    /// <summary> The SKU size. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Size { get; set; }

    /// <summary> The SKU tier. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Tier { get; set; }
}
