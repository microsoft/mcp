// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Schema;

/// <summary>
/// Represents a paged list of ADME schema descriptors.
/// </summary>
public sealed record SchemaListResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required IReadOnlyList<SchemaInfo> SchemaInfos { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Offset { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Count { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? TotalCount { get; init; }
}
