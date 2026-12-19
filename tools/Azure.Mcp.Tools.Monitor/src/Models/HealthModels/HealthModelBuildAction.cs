// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

[JsonConverter(typeof(JsonStringEnumConverter<HealthModelBuildAction>))]
public enum HealthModelBuildAction
{
    Created,
    Updated,
    Deleted,

    /// <summary>The build does not write to the resource. The live resource is the same as the manifest, or the resource to delete does not exist.</summary>
    Unchanged,
}
