// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectableItemInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectableItemType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? WorkloadType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? FriendlyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ServerName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ParentName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ProtectionState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ContainerName);
