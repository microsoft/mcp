// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record DrillResourceInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("type")] string? ResourceType = null,
    [property: JsonPropertyName("location")] string? Location = null,
    [property: JsonPropertyName("tags")] IReadOnlyDictionary<string, string>? Tags = null,
    [property: JsonPropertyName("properties")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement Properties = default,
    [property: JsonPropertyName("systemData")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement SystemData = default);
