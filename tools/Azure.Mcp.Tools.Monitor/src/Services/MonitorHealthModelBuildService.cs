// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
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
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(subscription), subscription),
            (nameof(resourceGroup), resourceGroup),
            (nameof(healthModel), healthModel),
            (nameof(manifest), manifest));
        var parsed = HealthModelBuildManifest.Parse(manifest, healthModel);
        var subscriptionId = await MonitorHealthModelService.ResolveSubscriptionId(AzureService, subscription, tenant, cancellationToken);
        var armClient = await CreateArmClientAsync(tenant, HealthModelApi.ClientOptions(), cancellationToken);
        var client = new HealthModelBuildClient(AzureService, armClient, HealthModelResource.CreateResourceIdentifier(subscriptionId, resourceGroup, healthModel));
        return await RunAsync(client, parsed, healthModel, cancellationToken);
    }

    internal static async Task<HealthModelBuildResult> RunAsync(IHealthModelBuildClient client, HealthModelBuildManifest manifest, string healthModel, CancellationToken cancellationToken)
    {
        var live = await ReadAsync(client, manifest, healthModel, cancellationToken);
        return await HealthModelBuildExecutor.RunAsync(
            HealthModelBuildPlanner.Plan(manifest, healthModel, live), client, MonitorHealthModelService.MaxConcurrentRequests, cancellationToken);
    }

    private static async Task<Dictionary<string, JsonObject>> ReadAsync(IHealthModelBuildClient client, HealthModelBuildManifest manifest, string healthModel, CancellationToken cancellationToken)
    {
        var live = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (await client.GetAsync(HealthModelKind.HealthModel, healthModel, cancellationToken) is not { } model)
        {
            return live;
        }

        live[HealthModelBuildManifest.Key(HealthModelKind.HealthModel, healthModel)] = model;
        var named = manifest.Writes.Select(write => (write.Kind, write.Name)).Concat(manifest.Deletes).Where(resource => resource.Kind != HealthModelKind.HealthModel).ToList();
        var found = new JsonObject?[named.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, named.Count),
            new ParallelOptions { MaxDegreeOfParallelism = MonitorHealthModelService.MaxConcurrentRequests, CancellationToken = cancellationToken },
            async (index, token) => found[index] = await client.GetAsync(named[index].Kind, named[index].Name, token));
        for (var index = 0; index < named.Count; index++)
        {
            if (found[index] is { } resource)
            {
                live[HealthModelBuildManifest.Key(named[index].Kind, named[index].Name)] = resource;
            }
        }

        return live;
    }
}
