// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Adme.Models.Search;

public sealed record SearchSort
{
    public required IReadOnlyList<string> Field { get; init; }

    public required IReadOnlyList<string> Order { get; init; }

    public IReadOnlyList<string>? Filter { get; init; }
}
