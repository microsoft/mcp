// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App.
/// </summary>
public sealed record DeploymentDetails(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("active"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Active,
    [property: JsonPropertyName("status"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? Status,
    [property: JsonPropertyName("author")] string Author,
    [property: JsonPropertyName("deployer")] string Deployer,
    [property: JsonPropertyName("startTime"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? StartTime,
    [property: JsonPropertyName("endTime"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? EndTime);
