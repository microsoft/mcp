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

    /// <summary>The build does not write the resource. The live resource already matches the manifest, or the resource to delete is absent.</summary>
    Unchanged,
}
