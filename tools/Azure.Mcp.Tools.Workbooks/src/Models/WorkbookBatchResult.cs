// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Workbooks.Models;

/// <summary>
/// Result of a batch operation with partial success handling.
/// </summary>
public sealed record WorkbookBatchResult(
    [property: JsonPropertyName("Succeeded")] IReadOnlyList<WorkbookInfo> Succeeded,
    [property: JsonPropertyName("Failed")] IReadOnlyList<WorkbookError> Failed
);

/// <summary>
/// Result of a batch delete operation.
/// </summary>
public sealed record WorkbookDeleteBatchResult(
    [property: JsonPropertyName("Succeeded")] IReadOnlyList<string> Succeeded,
    [property: JsonPropertyName("Failed")] IReadOnlyList<WorkbookError> Failed
);
