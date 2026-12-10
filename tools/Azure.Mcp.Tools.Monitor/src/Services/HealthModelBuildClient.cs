// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager;
using Azure.ResourceManager.CloudHealth;
using Azure.ResourceManager.Resources;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Calls the CloudHealth SDK for a build. The client starts each write and waits until it completes. Playback tests do not wait for the poll interval.</summary>
internal sealed class HealthModelBuildClient(IAzureService azureService, ArmClient armClient, ResourceIdentifier modelId)
    : BaseAzureService(azureService), IHealthModelBuildClient
{
    private HealthModelResource Model => armClient.GetHealthModelResource(modelId);

    private HealthModelCollection Models => armClient.GetResourceGroupResource(modelId.Parent).GetHealthModels();

    public async Task<object?> GetAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken) => type switch
    {
        HealthModelResourceType.HealthModel => Data(await Models.GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelResourceType.AuthenticationSettings => Data(await Model.GetHealthModelAuthenticationSettings().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelResourceType.SignalDefinitions => Data(await Model.GetHealthModelSignalDefinitions().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelResourceType.Entities => Data(await Model.GetHealthModelEntities().GetIfExistsAsync(name, cancellationToken: cancellationToken), resource => resource.Data),
        HealthModelResourceType.DiscoveryRules => Data(await Model.GetHealthModelDiscoveryRules().GetIfExistsAsync(name, cancellationToken), resource => resource.Data),
        HealthModelResourceType.Relationships => Data(await Model.GetHealthModelRelationships().GetIfExistsAsync(name, cancellationToken: cancellationToken), resource => resource.Data),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public Task PutAsync(HealthModelResourceType type, string name, object data, CancellationToken cancellationToken) => type switch
    {
        HealthModelResourceType.HealthModel => PutAsync(Models.CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelData)data, cancellationToken), cancellationToken),
        HealthModelResourceType.AuthenticationSettings => PutAsync(Model.GetHealthModelAuthenticationSettings().CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelAuthenticationSettingData)data, cancellationToken), cancellationToken),
        HealthModelResourceType.SignalDefinitions => PutAsync(Model.GetHealthModelSignalDefinitions().CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelSignalDefinitionData)data, cancellationToken), cancellationToken),
        HealthModelResourceType.Entities => PutAsync(Model.GetHealthModelEntities().CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelEntityData)data, cancellationToken), cancellationToken),
        HealthModelResourceType.DiscoveryRules => PutAsync(Model.GetHealthModelDiscoveryRules().CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelDiscoveryRuleData)data, cancellationToken), cancellationToken),
        HealthModelResourceType.Relationships => PutAsync(Model.GetHealthModelRelationships().CreateOrUpdateAsync(WaitUntil.Started, name, (HealthModelRelationshipData)data, cancellationToken), cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public async Task DeleteAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken) =>
        await WaitForLroCompletionAsync(await (type switch
        {
            HealthModelResourceType.AuthenticationSettings => armClient.GetHealthModelAuthenticationSettingResource(modelId.AppendChildResource(HealthModelBuildManifest.Section(type).ToLowerInvariant(), name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelResourceType.SignalDefinitions => armClient.GetHealthModelSignalDefinitionResource(modelId.AppendChildResource(HealthModelBuildManifest.Section(type).ToLowerInvariant(), name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelResourceType.Entities => armClient.GetHealthModelEntityResource(modelId.AppendChildResource(HealthModelBuildManifest.Section(type).ToLowerInvariant(), name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelResourceType.DiscoveryRules => armClient.GetHealthModelDiscoveryRuleResource(modelId.AppendChildResource(HealthModelBuildManifest.Section(type).ToLowerInvariant(), name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            HealthModelResourceType.Relationships => armClient.GetHealthModelRelationshipResource(modelId.AppendChildResource(HealthModelBuildManifest.Section(type).ToLowerInvariant(), name)).DeleteAsync(WaitUntil.Started, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type), "The build deletes only the resources of a health model. It does not delete the health model."),
        }), cancellationToken);

    private static object? Data<TResource>(NullableResponse<TResource> response, Func<TResource, object> dataOf)
        where TResource : class =>
        response.HasValue ? dataOf(response.Value!) : null;

    private async Task PutAsync<TResource>(Task<ArmOperation<TResource>> start, CancellationToken cancellationToken)
        where TResource : notnull =>
        await WaitForLroCompletionAsync(await start, cancellationToken);
}
