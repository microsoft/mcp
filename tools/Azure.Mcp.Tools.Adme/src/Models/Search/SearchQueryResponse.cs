// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Search;

public sealed record SearchQueryResponse
{
    [JsonPropertyName("results")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required IReadOnlyList<JsonElement> Results { get; init; }

    [JsonPropertyName("aggregations")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<SearchAggregation>? Aggregations { get; init; }

    [JsonPropertyName("phraseSuggestions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? PhraseSuggestions { get; init; }

    [JsonPropertyName("totalCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? TotalCount { get; init; }
}
