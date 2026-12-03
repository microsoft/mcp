// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record VaultCreateResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Location,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProvisioningState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PublicNetworkAccess = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? StorageRedundancy = null);
