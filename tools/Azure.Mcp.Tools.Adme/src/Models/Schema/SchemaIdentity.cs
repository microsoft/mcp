// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Schema;

/// <summary>
/// Identifies an ADME schema kind and version.
/// </summary>
public sealed record SchemaIdentity
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Authority { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Source { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EntityType { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionMajor { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionMinor { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? SchemaVersionPatch { get; init; }
}
