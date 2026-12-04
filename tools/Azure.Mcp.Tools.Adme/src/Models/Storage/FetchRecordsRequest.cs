// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents the request body of a multi-record fetch.
/// </summary>
public sealed record FetchRecordsRequest
{
    public required IReadOnlyList<string> Records { get; init; }

    public IReadOnlyList<string>? Attributes { get; init; }
}
