// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Describes the records created, updated, or skipped by an ADME storage upsert.
/// </summary>
public sealed record UpsertRecordsResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? RecordIds { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? SkippedRecordIds { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? RecordCount { get; init; }
}
