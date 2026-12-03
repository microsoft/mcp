// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Workbooks.Models;

/// <summary>
/// Result of a list workbooks operation with pagination metadata.
/// </summary>
public sealed record WorkbookListResult(
    [property: JsonPropertyName("Workbooks"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<WorkbookInfo> Workbooks,
    [property: JsonPropertyName("TotalCount"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? TotalCount,
    [property: JsonPropertyName("ContinuationToken"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContinuationToken
);
