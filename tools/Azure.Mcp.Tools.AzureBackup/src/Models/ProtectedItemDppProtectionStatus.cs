// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDppProtectionStatus(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<ProtectedItemDppError>? ErrorDetails,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<ProtectedItemDppError>? ProtectionStatusErrorDetails);
