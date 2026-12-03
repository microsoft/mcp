// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record OperationResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? JobId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? OperationId = null);
