// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Azure.Mcp.Tools.IoTHub.Models;

public record IoTHubQueryRunResult(
    List<JsonElement> Items,
    int Count,
    bool HasMore,
    string? Message)
{
    public string? NextCursor { get; init; }
}
