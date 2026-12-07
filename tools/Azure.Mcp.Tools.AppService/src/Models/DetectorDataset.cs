// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// A table and its rendering settings as returned by the App Service detector API.
/// </summary>
public sealed record DetectorDataset(
    [property: JsonPropertyName("Table"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] JsonElement? Table,
    [property: JsonPropertyName("RenderingProperties"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] JsonElement? RenderingProperties);
