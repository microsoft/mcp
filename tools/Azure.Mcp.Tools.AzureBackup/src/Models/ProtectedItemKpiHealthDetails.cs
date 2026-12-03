// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemKpiHealthDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceHealthStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<ProtectedItemHealthDetails>? ResourceHealthDetails);
