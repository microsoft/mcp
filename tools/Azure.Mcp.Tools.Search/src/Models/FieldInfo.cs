// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Search.Models;

public sealed record FieldInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Key,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Searchable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Filterable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Sortable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Facetable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Retrievable);
