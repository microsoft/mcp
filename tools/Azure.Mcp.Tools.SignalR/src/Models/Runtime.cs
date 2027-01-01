// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.SignalR.Models;

/// <summary>
/// Represents a SignalR service runtime configuration.
/// </summary>
public sealed class Runtime
{
    /// <summary> The resource id. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; set; }

    /// <summary> The identity configuration. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Identity? Identity { get; set; }

    /// <summary> The runtime kind. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; set; }

    /// <summary> The Azure region. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Location { get; set; }

    /// <summary> The SignalR service name. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Name { get; set; }

    /// <summary> The service properties. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RuntimeProperties? Properties { get; set; }

    /// <summary> The SKU information. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Sku? Sku { get; set; }

    /// <summary> Resource tags. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IDictionary<string, string>? Tags { get; set; }
}
