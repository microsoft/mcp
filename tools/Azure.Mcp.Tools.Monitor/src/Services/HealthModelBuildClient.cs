// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager;
using Azure.ResourceManager.CloudHealth;
using Azure.ResourceManager.Resources;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Calls the CloudHealth SDK for a build. The client starts each write and waits for completion. Playback tests do not poll in real time.</summary>
internal sealed class HealthModelBuildClient(IAzureService azureService, ArmClient armClient, ResourceIdentifier modelId)
    : BaseAzureService(azureService), IHealthModelBuildClient
{
    private HealthModelResource Model => armClient.GetHealthModelResource(modelId);

    private HealthModelCollection Models => armClient.GetResourceGroupResource(modelId.Parent).GetHealthModels();

    public async Task<JsonObject?> GetAsync(HealthModelKind kind, string name, CancellationToken cancellationToken) => kind switch
    {
        HealthModelKind.HealthModel => Json(await Models.GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelKind.AuthenticationSettings => Json(await Model.GetHealthModelAuthenticationSettings().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelKind.SignalDefinitions => Json(await Model.GetHealthModelSignalDefinitions().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelKind.Entities => Json(await Model.GetHealthModelEntities().GetIfExistsAsync(name, cancellationToken: cancellationToken), resource => resource.Data),
        HealthModelKind.DiscoveryRules => Json(await Model.GetHealthModelDiscoveryRules().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelKind.Relationships => Json(await Model.GetHealthModelRelationships().GetIfExistsAsync(name, cancellationToken: cancellationToken), resource => resource.Data),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public Task PutAsync(HealthModelKind kind, string name, JsonObject body, CancellationToken cancellationToken) => kind switch
    {
        HealthModelKind.HealthModel => PutAsync<HealthModelData, HealthModelResource>(Models.CreateOrUpdateAsync, name, body, cancellationToken),
        HealthModelKind.AuthenticationSettings => PutAsync<HealthModelAuthenticationSettingData, HealthModelAuthenticationSettingResource>(Model.GetHealthModelAuthenticationSettings().CreateOrUpdateAsync, name, body, cancellationToken),
        HealthModelKind.SignalDefinitions => PutAsync<HealthModelSignalDefinitionData, HealthModelSignalDefinitionResource>(Model.GetHealthModelSignalDefinitions().CreateOrUpdateAsync, name, body, cancellationToken),
        HealthModelKind.Entities => PutAsync<HealthModelEntityData, HealthModelEntityResource>(Model.GetHealthModelEntities().CreateOrUpdateAsync, name, body, cancellationToken),
        HealthModelKind.DiscoveryRules => PutAsync<HealthModelDiscoveryRuleData, HealthModelDiscoveryRuleResource>(Model.GetHealthModelDiscoveryRules().CreateOrUpdateAsync, name, body, cancellationToken),
        HealthModelKind.Relationships => PutAsync<HealthModelRelationshipData, HealthModelRelationshipResource>(Model.GetHealthModelRelationships().CreateOrUpdateAsync, name, body, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public async Task DeleteAsync(HealthModelKind kind, string name, CancellationToken cancellationToken) =>
        await WaitForLroCompletionAsync(await (kind switch
        {
            HealthModelKind.AuthenticationSettings => armClient.GetHealthModelAuthenticationSettingResource(modelId.AppendChildResource("authenticationsettings", name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelKind.SignalDefinitions => armClient.GetHealthModelSignalDefinitionResource(modelId.AppendChildResource("signaldefinitions", name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelKind.Entities => armClient.GetHealthModelEntityResource(modelId.AppendChildResource("entities", name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelKind.DiscoveryRules => armClient.GetHealthModelDiscoveryRuleResource(modelId.AppendChildResource("discoveryrules", name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelKind.Relationships => armClient.GetHealthModelRelationshipResource(modelId.AppendChildResource("relationships", name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "A build deletes the resources of a health model, not the model."),
        }), cancellationToken);

    private static JsonObject? Json<TResource, TData>(NullableResponse<TResource> response, Func<TResource, TData> dataOf)
        where TResource : class
        where TData : class, IPersistableModel<TData> =>
        response.HasValue ? HealthModelWire.Json(dataOf(response.Value!)) : null;

    private async Task PutAsync<TData, TResource>(
        Func<WaitUntil, string, TData, CancellationToken, Task<ArmOperation<TResource>>> createOrUpdate,
        string name,
        JsonObject body,
        CancellationToken cancellationToken)
        where TData : class, IPersistableModel<TData>
        where TResource : notnull =>
        await WaitForLroCompletionAsync(await createOrUpdate(WaitUntil.Started, name, HealthModelWire.Read<TData>(body), cancellationToken), cancellationToken);
}
