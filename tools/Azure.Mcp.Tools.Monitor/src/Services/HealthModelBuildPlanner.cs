// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Plans what a manifest does to a health model, from the manifest and the resources it names that are live. No I/O. The
/// resources stay JSON; the planner knows no property of one except the fields only the service sets. What the API accepts
/// in a resource (names, values, what may refer to what) is left to the API: its refusal comes back as that resource's error.
/// </summary>
internal static class HealthModelBuildPlanner
{
    // What the service sets on a resource. A manifest may carry these, as a resource read with 'inspect' does; they change nothing.
    private static readonly string[] s_envelope = ["name", "id", "type", "systemData", "etag"];
    private static readonly HashSet<string> s_serviceOwned = new(StringComparer.Ordinal) { "provisioningState", "healthState", "status", "discoveredBy", "entityName", "error", "principalId", "tenantId", "clientId" };

    /// <summary>
    /// One step for each resource the manifest names: the writes first, in the manifest's order, then the deletes.
    /// <paramref name="live"/> holds the resources that exist, by <see cref="HealthModelBuildManifest.Key"/>. Throws an
    /// <see cref="ArgumentException"/> when a named resource belongs to a model that does not exist, or that names every
    /// mistake in the manifest that the SDK would not send: a field it does not know, or a value of a type it cannot read.
    /// </summary>
    internal static List<HealthModelBuildStep> Plan(HealthModelBuildManifest manifest, string healthModel, IReadOnlyDictionary<string, JsonObject> live)
    {
        // A model that is gone has nothing in it to delete either: a mistyped model must not look like a build that finished.
        if (!live.ContainsKey(HealthModelBuildManifest.Key(HealthModelKind.HealthModel, healthModel))
            && manifest.Writes.All(write => write.Kind != HealthModelKind.HealthModel)
            && manifest.Writes.Count + manifest.Deletes.Count > 0)
        {
            throw new ArgumentException($"Health model '{healthModel}' does not exist. Check --health-model, --resource-group and --subscription, or add a healthModel section with its location to create it.");
        }

        var mistakes = new List<string>();
        var steps = manifest.Writes.Select(write => PlanWrite(write.Kind, write.Name, write.Body, live, mistakes)).ToList();
        steps.AddRange(manifest.Deletes.Select(delete => new HealthModelBuildStep(
            delete.Kind,
            delete.Name,
            live.ContainsKey(HealthModelBuildManifest.Key(delete.Kind, delete.Name)) ? HealthModelBuildAction.Deleted : HealthModelBuildAction.Unchanged)));
        return mistakes.Count > 0 ? throw HealthModelBuildManifest.Invalid(mistakes) : steps;
    }

    private static HealthModelBuildStep PlanWrite(HealthModelKind kind, string name, JsonObject body, IReadOnlyDictionary<string, JsonObject> live, List<string> mistakes)
    {
        var key = HealthModelBuildManifest.Key(kind, name);
        var current = live.GetValueOrDefault(key);
        try
        {
            var after = HealthModelWire.Writable(kind, HealthModelJson.Merge(current, body));
            var before = current is null ? null : HealthModelWire.Writable(kind, current);

            // What the service returned for this resource and the SDK does not send back is the service's own, whatever it is called.
            var kept = HealthModelJson.Paths(after);
            var returned = HealthModelJson.Paths(current);
            var unknown = HealthModelJson.Paths(body).Where(path => !kept.Contains(path) && !ServiceOwned(path) && !returned.Contains(path)).Order(StringComparer.Ordinal).ToList();
            if (unknown.Count > 0)
            {
                mistakes.Add($"{key}: CloudHealth API {HealthModelApi.Version} has no {string.Join(", ", unknown)}. Remove or correct {(unknown.Count == 1 ? "it" : "them")}.");
            }

            return new(kind, name, before is null ? HealthModelBuildAction.Created : JsonNode.DeepEquals(before, after) ? HealthModelBuildAction.Unchanged : HealthModelBuildAction.Updated, after);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or ArgumentException or InvalidCastException or KeyNotFoundException)
        {
            mistakes.Add($"{key} is not a valid object: {ex.Message.Split('\n')[0].Trim()}");
            return new(kind, name, HealthModelBuildAction.Unchanged);
        }
    }

    private static bool ServiceOwned(string path)
    {
        var segments = path.Split('.');
        return s_envelope.Contains(segments[0]) || segments.Any(s_serviceOwned.Contains);
    }
}
