// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>What a build did, or in a preview would do, to one object.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthModelBuildAction>))]
public enum HealthModelBuildAction
{
    Create,
    Update,
    Delete,

    /// <summary>The live object already is what the manifest asks for, or is already gone.</summary>
    Unchanged,

    /// <summary>The server's policy does not allow the change. A build with a blocked item writes nothing.</summary>
    Blocked,

    /// <summary>The service refused the change; the item's error says why.</summary>
    Failed,

    /// <summary>Not attempted because an object it depends on failed.</summary>
    Skipped,
}
