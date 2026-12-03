// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Provides CloudHealth operations for one resource after the planner finishes.</summary>
internal interface IHealthModelBuildClient
{
    /// <summary>Returns the resource in CloudHealth SDK JSON form. Returns null when the resource does not exist.</summary>
    Task<JsonObject?> GetAsync(HealthModelKind kind, string name, CancellationToken cancellationToken);

    /// <summary>Creates or replaces the resource. Waits for the operation to finish.</summary>
    Task PutAsync(HealthModelKind kind, string name, JsonObject body, CancellationToken cancellationToken);

    /// <summary>Deletes the resource. Waits for the operation to finish.</summary>
    Task DeleteAsync(HealthModelKind kind, string name, CancellationToken cancellationToken);
}
