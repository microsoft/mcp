// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App.
/// </summary>
public sealed record WebappDetails(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Type,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Location,
    [property: JsonPropertyName("kind"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Kind,
    [property: JsonPropertyName("enabled"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Enabled,
    [property: JsonPropertyName("state"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string State,
    [property: JsonPropertyName("resourceGroup"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string ResourceGroup,
    [property: JsonPropertyName("hostNames"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string> HostNames,
    [property: JsonPropertyName("lastModifiedTimeUtc"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastModifiedTimeUtc,
    [property: JsonPropertyName("sku"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Sku);
