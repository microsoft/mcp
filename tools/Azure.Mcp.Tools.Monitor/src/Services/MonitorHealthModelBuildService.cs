// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager.CloudHealth;

namespace Azure.Mcp.Tools.Monitor.Services;

internal sealed class MonitorHealthModelBuildService(IAzureService azureService)
    : BaseAzureService(azureService), IMonitorHealthModelBuildService
{
    public async Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        string manifest,
        string? location = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(subscription), subscription),
            (nameof(resourceGroup), resourceGroup),
            (nameof(healthModel), healthModel),
            (nameof(manifest), manifest));
        using var parsed = HealthModelBuildManifest.Parse(manifest);
        var subscriptionId = await MonitorHealthModelService.ResolveSubscriptionId(AzureService, subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, HealthModelApi.ClientOptions(), cancellationToken);
        var client = new HealthModelBuildClient(AzureService, armClient, HealthModelResource.CreateResourceIdentifier(subscriptionId, resourceGroup, healthModel));
        return await RunAsync(client, parsed, healthModel, location, cancellationToken);
    }

    internal static async Task<HealthModelBuildResult> RunAsync(IHealthModelBuildClient client, HealthModelBuildManifest manifest, string healthModel, string? location, CancellationToken cancellationToken)
    {
        var live = await ReadAsync(client, manifest, healthModel, cancellationToken);
        return await HealthModelBuildExecutor.RunAsync(
            HealthModelBuildPlanner.Plan(manifest, healthModel, location, live), client, MonitorHealthModelService.MaxConcurrentRequests, cancellationToken);
    }

    // Reads the health model and each resource that the manifest names. When the health model does not exist, it has no resources.
    private static async Task<Dictionary<string, object>> ReadAsync(IHealthModelBuildClient client, HealthModelBuildManifest manifest, string healthModel, CancellationToken cancellationToken)
    {
        var live = new Dictionary<string, object>(StringComparer.Ordinal);
        if (await client.GetAsync(HealthModelResourceType.HealthModel, healthModel, cancellationToken) is not { } model)
        {
            return live;
        }

        live[HealthModelBuildManifest.Key(HealthModelResourceType.HealthModel, healthModel)] = model;
        var named = manifest.Writes.Select(write => (write.Type, write.Name)).Concat(manifest.Deletes).ToList();
        var found = new object?[named.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, named.Count),
            new ParallelOptions { MaxDegreeOfParallelism = MonitorHealthModelService.MaxConcurrentRequests, CancellationToken = cancellationToken },
            async (index, token) => found[index] = await client.GetAsync(named[index].Type, named[index].Name, token));
        for (var index = 0; index < named.Count; index++)
        {
            if (found[index] is { } resource)
            {
                live[HealthModelBuildManifest.Key(named[index].Type, named[index].Name)] = resource;
            }
        }

        return live;
    }
}
