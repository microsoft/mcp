// Copyright (c) Microsoft Corporation.Expand commentComment on line R1Resolved
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App detector.
/// </summary>
public sealed record DetectorDetails(
    string Id,
    string Name,
    string Type,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Description,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Category,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string>? AnalysisTypes);
