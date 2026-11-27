// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// One health model in Azure, as a build sees it: the objects it holds, and the change one step makes. Everything a build
/// does to Azure goes through here, and an implementation calls nothing but the CloudHealth API.
/// </summary>
internal interface IHealthModelBuildClient
{
    /// <summary>The resource ID of the health model.</summary>
    string ModelId { get; }

    /// <summary>
    /// The health model and its objects of <paramref name="kinds"/>, each as the API returns it, by kind and name. A model that
    /// does not exist has none. Throws when a kind has more objects than a build reads, rather than return a part of them.
    /// </summary>
    Task<Dictionary<HealthModelKind, Dictionary<string, JsonObject>>> ReadAsync(IReadOnlySet<HealthModelKind> kinds, CancellationToken cancellationToken);

    /// <summary>Makes the change of one step and returns the object the service holds then, or null after a delete.</summary>
    Task<JsonObject?> WriteAsync(HealthModelBuildStep step, CancellationToken cancellationToken);
}
