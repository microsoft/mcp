// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Schema;

/// <summary>
/// Describes an ADME schema and its publication metadata.
/// </summary>
public sealed record SchemaInfo
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SchemaIdentity? SchemaIdentity { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Scope { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DateCreated { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreatedBy { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SchemaIdentity? SupersededBy { get; init; }
}
