// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App.
/// </summary>
public sealed record DeploymentDetails(
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Id,
    [property: JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Type,
    [property: JsonPropertyName("kind"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Kind,
    [property: JsonPropertyName("active"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Active,
    [property: JsonPropertyName("status"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? Status,
    [property: JsonPropertyName("author"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Author,
    [property: JsonPropertyName("deployer"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Deployer,
    [property: JsonPropertyName("startTime"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? StartTime,
    [property: JsonPropertyName("endTime"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? EndTime);
