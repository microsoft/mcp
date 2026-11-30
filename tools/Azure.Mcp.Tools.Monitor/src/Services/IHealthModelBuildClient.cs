// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// One health model in Azure, as a build sees it: one call for one resource. Everything a build does to Azure goes through here,
/// and an implementation calls nothing but the CloudHealth API.
/// </summary>
internal interface IHealthModelBuildClient
{
    /// <summary>The resource as the API returns it, or null when it does not exist. For the health model itself, <paramref name="name"/> is the model's.</summary>
    Task<JsonObject?> GetAsync(HealthModelKind kind, string name, CancellationToken cancellationToken);

    /// <summary>Creates the resource, or replaces it with <paramref name="body"/>, and returns when the API is done.</summary>
    Task PutAsync(HealthModelKind kind, string name, JsonObject body, CancellationToken cancellationToken);

    /// <summary>Deletes a resource of the model, and returns when the API is done.</summary>
    Task DeleteAsync(HealthModelKind kind, string name, CancellationToken cancellationToken);
}
