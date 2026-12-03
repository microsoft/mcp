// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// A table and its rendering settings as returned by the App Service detector API.
/// </summary>
public sealed record DetectorDataset(JsonElement? Table, JsonElement? RenderingProperties);
