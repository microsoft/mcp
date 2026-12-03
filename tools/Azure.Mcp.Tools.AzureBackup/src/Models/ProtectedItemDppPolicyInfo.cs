// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDppPolicyInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? PolicyParameters);
