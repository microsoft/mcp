// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemHealthDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? Recommendations);
