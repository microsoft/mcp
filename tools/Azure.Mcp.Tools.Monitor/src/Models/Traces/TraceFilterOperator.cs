// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

[JsonConverter(typeof(JsonStringEnumConverter<TraceFilterOperator>))]
internal enum TraceFilterOperator
{
    Equals,
    NotEquals,
    In,
    NotIn,
    Gt,
    Lt,
    Contains,
    NotContains,
    Between,
    NotBetween,
}
