// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDppError(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? RecommendedAction,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Target,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsRetryable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsUserError,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<ProtectedItemDppError>? Details,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDppError? InnerError,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyDictionary<string, string>? Properties);
