// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDppDataSourceReference(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? DataSourceType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceLocation,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ObjectType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceUriString,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ResourceProperties);
