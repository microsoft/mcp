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

    /// <summary>Nothing was written: the live resource already is what the manifest asks for, or a resource to delete is already gone.</summary>
    Unchanged,
}
