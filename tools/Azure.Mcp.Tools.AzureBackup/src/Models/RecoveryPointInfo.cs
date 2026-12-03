// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record RecoveryPointInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? RecoveryPointTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? RecoveryPointType);
