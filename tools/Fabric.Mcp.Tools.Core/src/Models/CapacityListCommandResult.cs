// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Core.Models;

/// <summary>One page of capacity metadata and the unchanged continuation information.</summary>
public sealed record CapacityListCommandResult(
    List<FabricCapacityMetadata> Capacities,
    string? ContinuationToken,
    string? ContinuationUri)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NextCursor { get; init; }
}
