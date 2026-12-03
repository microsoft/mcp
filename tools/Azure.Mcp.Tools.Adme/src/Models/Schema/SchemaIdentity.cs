// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Schema;

/// <summary>
/// Identifies an ADME schema kind and version.
/// </summary>
public sealed record SchemaIdentity
{
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; init; }

    [JsonPropertyName("authority")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Authority { get; init; }

    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Source { get; init; }

    [JsonPropertyName("entityType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EntityType { get; init; }

    [JsonPropertyName("schemaVersionMajor")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionMajor { get; init; }

    [JsonPropertyName("schemaVersionMinor")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionMinor { get; init; }

    [JsonPropertyName("schemaVersionPatch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionPatch { get; init; }
}
