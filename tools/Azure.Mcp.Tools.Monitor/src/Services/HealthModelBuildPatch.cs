// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// One edit made to several named objects of a kind: values to set and values to remove, each at a JSON Pointer into the
/// object. The names are exact, so a patch reaches the objects it lists and no others.
/// </summary>
internal sealed record HealthModelBuildPatch(
    HealthModelKind Kind,
    IReadOnlyList<string> Names,
    IReadOnlyList<(string Pointer, JsonNode? Value)> Set,
    IReadOnlyList<string> Remove);
