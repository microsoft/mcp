// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>Whether a build only reports its changes or also makes them.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthModelBuildMode>))]
public enum HealthModelBuildMode
{
    /// <summary>Plans the changes and writes nothing. The default.</summary>
    Preview,

    /// <summary>Plans the changes, then makes them.</summary>
    Apply,
}
