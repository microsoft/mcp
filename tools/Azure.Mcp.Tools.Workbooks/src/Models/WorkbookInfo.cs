// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Workbooks.Models;

public sealed record WorkbookInfo(
    [property: JsonPropertyName("WorkbookId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string WorkbookId,
    [property: JsonPropertyName("DisplayName"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? DisplayName,
    [property: JsonPropertyName("Description"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Description,
    [property: JsonPropertyName("Category"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Category,
    [property: JsonPropertyName("Location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("Kind"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Kind,
    [property: JsonPropertyName("Tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Tags,
    [property: JsonPropertyName("SerializedData"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SerializedData,
    [property: JsonPropertyName("Version"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Version,
    [property: JsonPropertyName("TimeModified"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? TimeModified,
    [property: JsonPropertyName("UserId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UserId,
    [property: JsonPropertyName("SourceId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SourceId
);
