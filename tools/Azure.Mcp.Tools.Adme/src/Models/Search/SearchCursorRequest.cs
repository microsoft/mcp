// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Azure.Mcp.Tools.Adme.Models.Search;

public sealed record SearchCursorRequest
{
    public required IReadOnlyList<string> Kind { get; init; }

    public string? Query { get; init; }

    public string? SuggestPhrase { get; init; }

    public int? Limit { get; init; }

    public IReadOnlyList<string>? ReturnedFields { get; init; }

    public string? Cursor { get; init; }

    public SearchSort? Sort { get; init; }

    public JsonElement? SpatialFilter { get; init; }

    public bool? QueryAsOwner { get; init; }

    public IReadOnlyList<string>? ExcludedFields { get; init; }

    public IReadOnlyList<string>? HighlightedFields { get; init; }
}
