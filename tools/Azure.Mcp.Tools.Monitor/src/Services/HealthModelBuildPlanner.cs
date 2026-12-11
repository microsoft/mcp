// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager.CloudHealth;
using Azure.ResourceManager.Models;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Makes the build steps from the manifest and the live resources. The planner does no I/O. It finds all mistakes before the build writes.</summary>
internal static class HealthModelBuildPlanner
{
    internal static List<HealthModelBuildStep> Plan(
        HealthModelBuildManifest manifest,
        string healthModel,
        string? location,
        IReadOnlyDictionary<string, object> live)
    {
        var steps = new List<HealthModelBuildStep>();
        if (live.GetValueOrDefault(HealthModelBuildManifest.Key(HealthModelResourceType.HealthModel, healthModel)) is not HealthModelData model)
        {
            steps.Add(PlanModel(manifest, healthModel, location));
        }
        else if (location is not null && model.Location != new AzureLocation(location))
        {
            throw new ArgumentException(
                $"Health model '{healthModel}' is in {model.Location}, not in {location}. Remove --location, or make sure that --health-model is correct.");
        }

        var mistakes = new List<string>();
        steps.AddRange(manifest.Writes.Select(write => PlanWrite(write.Type, write.Name, write.Body, live, mistakes)));
        steps.AddRange(manifest.Deletes.Select(delete =>
            new HealthModelBuildStep(
                delete.Type,
                delete.Name,
                live.ContainsKey(HealthModelBuildManifest.Key(delete.Type, delete.Name))
                    ? HealthModelBuildAction.Deleted
                    : HealthModelBuildAction.Unchanged)));

        return mistakes.Count > 0
            ? throw HealthModelBuildManifest.Invalid(mistakes)
            : steps;
    }

    // The build creates a health model only when the caller sets --location. Thus a misspelled name cannot create a model.
    private static HealthModelBuildStep PlanModel(HealthModelBuildManifest manifest, string healthModel, string? location)
    {
        if (location is null)
        {
            throw new ArgumentException(
                $"Health model '{healthModel}' does not exist. Make sure that --health-model, --resource-group, and --subscription are correct. To create the health model, set --location.");
        }

        if (manifest.Deletes.Count > 0)
        {
            throw new ArgumentException(
                $"Health model '{healthModel}' does not exist, thus it has no resources to delete. Remove the delete section, or make sure that --health-model is correct.");
        }

        // An authentication setting uses an identity of the health model. Thus a new health model gets a system-assigned identity.
        var data = new HealthModelData(new AzureLocation(location))
        {
            Identity = new ManagedServiceIdentity(ManagedServiceIdentityType.SystemAssigned),
        };
        return new(HealthModelResourceType.HealthModel, healthModel, HealthModelBuildAction.Created, data);
    }

    private static HealthModelBuildStep PlanWrite(
        HealthModelResourceType type,
        string name,
        JsonElement patch,
        IReadOnlyDictionary<string, object> live,
        List<string> mistakes)
    {
        var key = HealthModelBuildManifest.Key(type, name);
        try
        {
            using var before = live.TryGetValue(key, out var current) ? HealthModelWire.Write(current) : null;
            var dataType = HealthModelWire.DataType(type);

            // The live resource gives the discriminator of a partial manifest resource, for example the signalKind of a signal.
            var unknown = SdkModelSchema.UnknownPaths(dataType, Json(HealthModelJson.Merge(before?.RootElement, patch, keepNull: true)), HealthModelWire.Context);
            var (data, missing) = SdkModelSchema.Read(dataType, Json(HealthModelJson.Merge(before?.RootElement, patch)), HealthModelWire.Context);
            if (unknown.Count > 0)
            {
                mistakes.Add($"{key}: CloudHealth API {HealthModelApi.Version} does not support {Quote(unknown)}. Property names are case-sensitive.");
            }

            if (missing.Count > 0)
            {
                mistakes.Add($"{key}: CloudHealth API {HealthModelApi.Version} requires {Quote(missing)}. Add a value to the manifest.");
            }

            using var after = HealthModelWire.Write(data);
            var action = before is null
                ? HealthModelBuildAction.Created
                : JsonElement.DeepEquals(before.RootElement, after.RootElement)
                    ? HealthModelBuildAction.Unchanged
                    : HealthModelBuildAction.Updated;
            return new(type, name, action, data);
        }
        catch (Exception ex) when (SdkModelSchema.IsReadError(ex))
        {
            mistakes.Add($"{key} is not a valid object: {ex.Message.Split('\n')[0].Trim()}");
            return new(type, name, HealthModelBuildAction.Unchanged);
        }
    }

    private static BinaryData Json(JsonObject json) => BinaryData.FromString(json.ToJsonString());

    private static string Quote(List<string> paths) => string.Join(", ", paths.Select(path => $"'{path}'"));
}
