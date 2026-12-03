// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

public sealed record TraceQueryCommandResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] TraceQueryResult Result);
