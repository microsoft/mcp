// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

public interface IMonitorHealthModelBuildService
{
    /// <summary>Creates, updates, or deletes the CloudHealth resources that a manifest names in one health model.</summary>
    Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        string manifest,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
