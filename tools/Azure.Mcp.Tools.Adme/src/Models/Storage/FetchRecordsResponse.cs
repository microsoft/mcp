// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents the response of a multi-record fetch.
/// </summary>
public sealed record FetchRecordsResponse
{
    [JsonPropertyName("records")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required IReadOnlyList<StorageRecord> Records { get; init; }

    [JsonPropertyName("invalidRecords")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? InvalidRecords { get; init; }

    [JsonPropertyName("retryRecords")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? RetryRecords { get; init; }

    [JsonPropertyName("notFound")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string>? NotFound { get; init; }

    [JsonPropertyName("conversionStatuses")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<ConversionStatus>? ConversionStatuses { get; init; }
}
