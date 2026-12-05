// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents details about a Web App.
/// </summary>
public sealed record DeploymentDetails(
    string Id,
    string Type,
    string Kind,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? Active,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? Status,
    string Author,
    string Deployer,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? StartTime,
    [property:  JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? EndTime);
