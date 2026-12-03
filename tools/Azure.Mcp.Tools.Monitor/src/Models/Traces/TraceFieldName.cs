// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

/// <summary>
/// A trace store field. <see cref="Fields"/> is populated only for nested Struct fields.
/// </summary>
public sealed class TraceFieldName
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Name { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string DataType { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<TraceFieldName>? Fields { get; init; }
}
