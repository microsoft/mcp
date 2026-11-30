// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

public interface IMonitorHealthModelBuildService
{
    /// <summary>
    /// Creates, updates and deletes the resources a manifest of CloudHealth API objects names in one health model. Calls only the CloudHealth SDK.
    /// </summary>
    /// <param name="subscription">Subscription ID or name.</param>
    /// <param name="resourceGroup">The resource group containing the health model.</param>
    /// <param name="healthModel">The health model name.</param>
    /// <param name="manifest">The manifest, as JSON text.</param>
    /// <param name="tenant">Optional tenant ID.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resources the build is done with, and those it is not.</returns>
    Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        string manifest,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
