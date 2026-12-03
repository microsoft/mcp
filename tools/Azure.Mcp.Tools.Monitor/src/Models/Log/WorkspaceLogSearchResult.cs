// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Log;

public sealed record WorkspaceLogSearchResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Table,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Plan,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Timespan,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<LogSearchColumn> Columns,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<IReadOnlyList<JsonElement>> Rows,
    int RowCount,
    int Limit,
    bool IsPartial,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] LogSearchError? Error);
