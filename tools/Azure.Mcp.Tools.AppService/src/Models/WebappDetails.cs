// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App.
/// </summary>
public sealed record WebappDetails(
    string Name,
    string Type,
    string Location,
    string Kind,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Enabled,
    string State,
    string ResourceGroup,
    IReadOnlyList<string> HostNames,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastModifiedTimeUtc,
    string Sku);
