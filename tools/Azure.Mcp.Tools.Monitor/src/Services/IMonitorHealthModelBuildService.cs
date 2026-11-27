// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

public interface IMonitorHealthModelBuildService
{
    /// <summary>
    /// Plans what a manifest of CloudHealth API objects does to one health model, and with <see cref="HealthModelBuildMode.Apply"/> does it.
    /// Calls only the CloudHealth SDK. Nothing is written in a preview, nor when the server's policy blocks any of the changes.
    /// </summary>
    /// <param name="subscription">Subscription ID or name.</param>
    /// <param name="resourceGroup">The resource group containing the health model.</param>
    /// <param name="healthModel">The health model name.</param>
    /// <param name="request">The manifest, whether to apply it, and what to return.</param>
    /// <param name="tenant">Optional tenant ID.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The counts and items of the build.</returns>
    Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        HealthModelBuildRequest request,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
