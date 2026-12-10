// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Provides CloudHealth SDK operations for one resource.</summary>
internal interface IHealthModelBuildClient
{
    /// <summary>Returns the CloudHealth SDK data model for the resource, or null when it does not exist.</summary>
    Task<object?> GetAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken);

    /// <summary>Creates or replaces the resource from its CloudHealth SDK data model. Waits until the operation completes.</summary>
    Task PutAsync(HealthModelResourceType type, string name, object data, CancellationToken cancellationToken);

    /// <summary>Deletes the resource. Waits until the operation completes.</summary>
    Task DeleteAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken);
}
