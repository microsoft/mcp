// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

public interface IMonitorHealthModelBuildService
{
    /// <summary>
    /// Creates, updates, or deletes the CloudHealth resources that a manifest names in one health model. When the health model
    /// does not exist and <paramref name="location"/> is set, the method creates the health model.
    /// </summary>
    Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        string manifest,
        string? location = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
