// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Search;

public sealed record SearchAggregation
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Key { get; init; }

    public long Count { get; init; }
}
