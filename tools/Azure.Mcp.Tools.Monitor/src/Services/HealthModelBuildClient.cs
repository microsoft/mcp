// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager;
using Azure.ResourceManager.CloudHealth;
using Azure.ResourceManager.Resources;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>The CloudHealth SDK calls of a build. Long-running operations are started and then waited for, so that playback tests need not poll in real time.</summary>
internal sealed class HealthModelBuildClient(IAzureService azureService, ArmClient armClient, ResourceIdentifier modelId)
    : BaseAzureService(azureService), IHealthModelBuildClient
{
    public string ModelId => modelId.ToString();

    public async Task<Dictionary<HealthModelKind, Dictionary<string, JsonObject>>> ReadAsync(IReadOnlySet<HealthModelKind> kinds, CancellationToken cancellationToken)
    {
        var live = new Dictionary<HealthModelKind, Dictionary<string, JsonObject>>();
        var existing = await armClient.GetResourceGroupResource(modelId.Parent).GetHealthModels().GetIfExistsAsync(modelId.Name, cancellationToken);
        if (!existing.HasValue)
        {
            return live;
        }

        live[HealthModelKind.HealthModel] = new(StringComparer.OrdinalIgnoreCase) { [modelId.Name] = HealthModelWire.Json(existing.Value!.Data) };
        foreach (var kind in kinds)
        {
            var (items, truncated) = await ListAsync(existing.Value, kind, cancellationToken);
            if (truncated)
            {
                throw new InvalidOperationException($"Health model '{modelId.Name}' has more than {MonitorHealthModelService.MaxListed} {HealthModelBuildManifest.Section(kind)}, more than a build reads.");
            }

            live[kind] = items.ToDictionary(
                item => item.GetProperty("name").GetString()!,
                item => JsonNode.Parse(item.GetRawText())!.AsObject(),
                StringComparer.OrdinalIgnoreCase);
        }

        return live;
    }

    public async Task<JsonObject?> WriteAsync(HealthModelBuildStep step, CancellationToken cancellationToken)
    {
        var model = armClient.GetHealthModelResource(modelId);
        if (step.Action == HealthModelBuildAction.Delete)
        {
            var operation = await (step.Kind switch
            {
                HealthModelKind.HealthModel => model.DeleteAsync(WaitUntil.Started, cancellationToken),
                HealthModelKind.AuthenticationSettings => armClient.GetHealthModelAuthenticationSettingResource(modelId.AppendChildResource("authenticationsettings", step.Name)).DeleteAsync(WaitUntil.Started, cancellationToken),
                HealthModelKind.SignalDefinitions => armClient.GetHealthModelSignalDefinitionResource(modelId.AppendChildResource("signaldefinitions", step.Name)).DeleteAsync(WaitUntil.Started, cancellationToken),
                HealthModelKind.Entities => armClient.GetHealthModelEntityResource(modelId.AppendChildResource("entities", step.Name)).DeleteAsync(WaitUntil.Started, cancellationToken),
                HealthModelKind.DiscoveryRules => armClient.GetHealthModelDiscoveryRuleResource(modelId.AppendChildResource("discoveryrules", step.Name)).DeleteAsync(WaitUntil.Started, cancellationToken),
                HealthModelKind.Relationships => armClient.GetHealthModelRelationshipResource(modelId.AppendChildResource("relationships", step.Name)).DeleteAsync(WaitUntil.Started, cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(step)),
            });
            await WaitForLroCompletionAsync(operation, cancellationToken);
            return null;
        }

        return await (step.Kind switch
        {
            HealthModelKind.HealthModel => PutAsync<HealthModelData, HealthModelResource>(armClient.GetResourceGroupResource(modelId.Parent).GetHealthModels().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            HealthModelKind.AuthenticationSettings => PutAsync<HealthModelAuthenticationSettingData, HealthModelAuthenticationSettingResource>(model.GetHealthModelAuthenticationSettings().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            HealthModelKind.SignalDefinitions => PutAsync<HealthModelSignalDefinitionData, HealthModelSignalDefinitionResource>(model.GetHealthModelSignalDefinitions().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            HealthModelKind.Entities => PutAsync<HealthModelEntityData, HealthModelEntityResource>(model.GetHealthModelEntities().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            HealthModelKind.DiscoveryRules => PutAsync<HealthModelDiscoveryRuleData, HealthModelDiscoveryRuleResource>(model.GetHealthModelDiscoveryRules().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            HealthModelKind.Relationships => PutAsync<HealthModelRelationshipData, HealthModelRelationshipResource>(model.GetHealthModelRelationships().CreateOrUpdateAsync, resource => resource.Data, step, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(step)),
        });
    }

    private static Task<(List<JsonElement> Items, bool Truncated)> ListAsync(HealthModelResource model, HealthModelKind kind, CancellationToken cancellationToken) => kind switch
    {
        HealthModelKind.AuthenticationSettings => MonitorHealthModelService.ListAsync(model.GetHealthModelAuthenticationSettings().GetAllAsync(cancellationToken), cancellationToken),
        HealthModelKind.SignalDefinitions => MonitorHealthModelService.ListAsync(model.GetHealthModelSignalDefinitions().GetAllAsync(null, cancellationToken), cancellationToken),
        HealthModelKind.Entities => MonitorHealthModelService.ListAsync(model.GetHealthModelEntities().GetAllAsync(null, cancellationToken), cancellationToken),
        HealthModelKind.DiscoveryRules => MonitorHealthModelService.ListAsync(model.GetHealthModelDiscoveryRules().GetAllAsync(null, cancellationToken), cancellationToken),
        HealthModelKind.Relationships => MonitorHealthModelService.ListAsync(model.GetHealthModelRelationships().GetAllAsync(null, cancellationToken), cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static async Task<JsonObject?> PutAsync<TData, TResource>(
        Func<WaitUntil, string, TData, CancellationToken, Task<ArmOperation<TResource>>> createOrUpdate,
        Func<TResource, TData> dataOf,
        HealthModelBuildStep step,
        CancellationToken cancellationToken)
        where TData : class, IPersistableModel<TData>
        where TResource : notnull
    {
        var operation = await createOrUpdate(WaitUntil.Started, step.Name, HealthModelWire.Read<TData>(step.Body!), cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);
        return HealthModelWire.Json(dataOf(operation.Value));
    }
}
