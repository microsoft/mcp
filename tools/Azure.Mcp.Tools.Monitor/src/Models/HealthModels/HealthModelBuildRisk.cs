// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>What a wrong change would cost. An apply with a High change must carry the plan ID of a preview.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthModelBuildRisk>))]
public enum HealthModelBuildRisk
{
    Low,
    High,
}
