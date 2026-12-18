// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.SignalR.Commands;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.SignalR.Models;

/// <summary>
/// Represents managed identity configuration of the SignalR resource.
/// </summary>
public sealed class Identity
{
    /// <summary> The identity type. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Type { get; set; }

    /// <summary> Details of the managed identity. </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(ManagedIdentityInfoJsonConverter))]
    public ManagedIdentityInfo? ManagedIdentityInfo { get; set; }
}
