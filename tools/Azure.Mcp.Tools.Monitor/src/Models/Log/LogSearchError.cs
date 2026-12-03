// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Log;

public sealed record LogSearchError(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<LogSearchErrorDetail> Details);
