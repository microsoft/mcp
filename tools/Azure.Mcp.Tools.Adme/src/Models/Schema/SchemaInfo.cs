// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Schema;

/// <summary>
/// Describes an ADME schema and its publication metadata.
/// </summary>
public sealed record SchemaInfo
{
    [JsonPropertyName("schemaIdentity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SchemaIdentity? SchemaIdentity { get; init; }

    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; init; }

    [JsonPropertyName("scope")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Scope { get; init; }

    [JsonPropertyName("dateCreated")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DateCreated { get; init; }

    [JsonPropertyName("createdBy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreatedBy { get; init; }

    [JsonPropertyName("supersededBy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SchemaIdentity? SupersededBy { get; init; }
}
