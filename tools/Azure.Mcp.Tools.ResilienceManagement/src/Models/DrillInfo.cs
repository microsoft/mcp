// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record DrillInfo(
    string Id,
    string Name,
    [property: JsonPropertyName("type")] string? ResourceType = null,
    string? Location = null,
    IReadOnlyDictionary<string, string>? Tags = null,
    JsonElement? Properties = null,
    JsonElement? SystemData = null,
    JsonElement? Identity = null);
