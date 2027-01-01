// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Azure.Mcp.Tools.IoTHub.Models;

public record QueryDiscoveredField(
    string Field,
    string Type,
    List<JsonElement> Examples);
