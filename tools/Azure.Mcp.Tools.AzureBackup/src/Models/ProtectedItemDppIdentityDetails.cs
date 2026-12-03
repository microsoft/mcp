// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDppIdentityDetails(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? UserAssignedIdentityArmUri,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? UseSystemAssignedIdentity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? UserAssignedIdentityId);
