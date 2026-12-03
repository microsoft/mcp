// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Workbooks.Models;

/// <summary>
/// Result of a batch operation with partial success handling.
/// </summary>
public sealed record WorkbookBatchResult(
    [property: JsonPropertyName("Succeeded"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<WorkbookInfo> Succeeded,
    [property: JsonPropertyName("Failed"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<WorkbookError> Failed
);

/// <summary>
/// Result of a batch delete operation.
/// </summary>
public sealed record WorkbookDeleteBatchResult(
    [property: JsonPropertyName("Succeeded"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string> Succeeded,
    [property: JsonPropertyName("Failed"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<WorkbookError> Failed
);
