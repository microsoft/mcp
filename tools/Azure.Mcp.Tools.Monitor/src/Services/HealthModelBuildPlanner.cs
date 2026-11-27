// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Plans what a manifest does to a health model, from the manifest, the objects that are live, and the policy. The same inputs always
/// give the same plan, with no I/O, so a preview and the apply that follows it agree, and the plan's ID tells when they do not.
/// The plan lists every object the manifest names in the order to change them: creates and updates first, the referenced before
/// the referencing, then deletes, the referencing before the referenced, and only when every write succeeded. A reparented
/// entity therefore has its new relationship before it loses the old one, and keeps the old one when the new one fails. The objects themselves stay JSON; the planner knows no property of one except where an entity
/// sits and the four properties that name another object.
/// </summary>
internal static class HealthModelBuildPlanner
{
    private const int MaxProblems = 8;

    // What the service sets on an object. A manifest may carry these, as an object read with 'inspect' does; they change nothing.
    private static readonly string[] s_envelope = ["name", "id", "type", "systemData", "etag"];
    private static readonly HashSet<string> s_serviceOwned = new(StringComparer.Ordinal) { "provisioningState", "healthState", "status", "discoveredBy", "entityName", "error", "principalId", "tenantId", "clientId" };

    // The properties whose value is the name of another object of the model, and the kind of that object.
    private static readonly Dictionary<string, HealthModelKind> s_references = new(StringComparer.Ordinal)
    {
        ["parentEntityName"] = HealthModelKind.Entities,
        ["childEntityName"] = HealthModelKind.Entities,
        ["authenticationSetting"] = HealthModelKind.AuthenticationSettings,
        ["signalDefinitionName"] = HealthModelKind.SignalDefinitions,
    };

    /// <summary>
    /// The kinds of live objects <see cref="Plan"/> needs to see besides the health model: the kinds the manifest names, patches or deletes,
    /// and entities and relationships together, because relationships decide where an entity goes and what goes with it when it is deleted.
    /// </summary>
    internal static IReadOnlySet<HealthModelKind> Needs(HealthModelBuildManifest manifest)
    {
        var kinds = manifest.Objects.Select(item => item.Kind)
            .Concat(manifest.Patches.Select(patch => patch.Kind))
            .Concat(manifest.Deletes.Select(delete => delete.Kind))
            .Where(kind => kind != HealthModelKind.HealthModel)
            .ToHashSet();
        if (kinds.Contains(HealthModelKind.Entities) || kinds.Contains(HealthModelKind.Relationships))
        {
            kinds.Add(HealthModelKind.Entities);
            kinds.Add(HealthModelKind.Relationships);
        }

        // A model delete takes every object in the model with it, so the plan has to see them all.
        if (manifest.Deletes.Any(delete => delete.Kind == HealthModelKind.HealthModel))
        {
            kinds.UnionWith(Enum.GetValues<HealthModelKind>().Where(kind => kind != HealthModelKind.HealthModel));
        }

        return kinds;
    }

    /// <summary>
    /// Plans the manifest against <paramref name="live"/>, which holds the objects of each kind that exist by name. A kind missing from
    /// it is taken to have none. Throws an <see cref="ArgumentException"/> naming what is wrong when the manifest cannot be planned:
    /// a field the SDK cannot send, or a patch of an object that does not exist. What the API accepts in an object (names, lengths,
    /// values, what may refer to what) is left to the API: its refusal of a step comes back as that step's error.
    /// </summary>
    internal static HealthModelBuildPlan Plan(
        HealthModelBuildManifest manifest,
        string healthModel,
        string modelId,
        IReadOnlyDictionary<HealthModelKind, Dictionary<string, JsonObject>> live,
        HealthModelBuildPolicy policy)
    {
        var problems = new List<string>();
        var works = new List<Work>();
        var known = new Dictionary<string, Work>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, JsonObject> Live(HealthModelKind kind) => live.TryGetValue(kind, out var objects) ? objects : new();
        Work Get(HealthModelKind kind, string name)
        {
            if (!known.TryGetValue(Key(kind, name), out var work))
            {
                work = new Work(kind, name, Live(kind).GetValueOrDefault(name));
                known[Key(kind, name)] = work;
                works.Add(work);
            }

            return work;
        }

        foreach (var (kind, name, body) in manifest.Objects)
        {
            var work = Get(kind, name);
            work.Asked.UnionWith(HealthModelJson.Paths(body));
            work.Merged = (JsonObject)HealthModelJson.Merge(work.Live, body);
        }

        foreach (var (kind, name) in manifest.Deletes)
        {
            Get(kind, name).Delete = true;
        }

        foreach (var (patch, index) in manifest.Patches.Select((patch, index) => (patch, index)))
        {
            foreach (var name in patch.Names)
            {
                var work = Get(patch.Kind, name);
                if (work.Delete)
                {
                    problems.Add($"{work.Label} is both patched and deleted.");
                }
                else if ((work.Merged ?? work.Live) is not { } current)
                {
                    problems.Add($"patches[{index}]: {work.Label} does not exist.");
                }
                else
                {
                    work.Merged = Edited(current, patch, problem => problems.Add($"patches[{index}] on {work.Label}: {problem}"), work.Asked);
                }
            }
        }

        DeleteRelationshipsOfDeletedEntities(works, Get, Live);
        var modelExists = Live(HealthModelKind.HealthModel).ContainsKey(healthModel);
        var modelWritten = works.Any(work => work.Kind == HealthModelKind.HealthModel && !work.Delete);
        // A model that is gone is already deleted, but its objects are not "already gone": the model may be a mistyped one.
        if (!modelExists && !modelWritten && works.Any(work => work.Kind != HealthModelKind.HealthModel))
        {
            problems.Add($"Health model '{healthModel}' does not exist. Check --health-model, --resource-group and --subscription, or add a healthModel section with its location to create it.");
        }

        PlaceEntities(works, known, Live);
        var steps = works.Where(work => work.Delete || work.Merged is not null).Select(work => Classify(work, policy, problems)).ToList();
        if (problems.Count > 0)
        {
            throw new ArgumentException(string.Join(' ', problems.Take(MaxProblems)) + (problems.Count > MaxProblems ? $" ({problems.Count - MaxProblems} more)" : string.Empty));
        }

        var scheduled = Schedule(steps);
        return new(scheduled, PlanId(modelId, scheduled, live));
    }

    // The object after a patch's edits. Reports each pointer that cannot be followed, and adds the paths the patch sets to those asked for.
    private static JsonObject Edited(JsonObject current, HealthModelBuildPatch patch, Action<string> report, HashSet<string> asked)
    {
        var edited = (JsonObject)current.DeepClone();
        foreach (var (pointer, value) in patch.Set)
        {
            if (HealthModelJson.Edit(edited, pointer, value, remove: false, out var path) is { } problem)
            {
                report(problem);
            }
            else
            {
                asked.UnionWith(HealthModelJson.Paths(value, path));
            }
        }

        foreach (var pointer in patch.Remove)
        {
            if (HealthModelJson.Edit(edited, pointer, null, remove: true, out _) is { } problem)
            {
                report(problem);
            }
        }

        return edited;
    }

    // A relationship cannot outlive an entity it joins, and deleting one loses nothing an entity does not also lose. So the
    // relationships of a deleted entity are deleted with it, each as a step of its own that the preview shows.
    private static void DeleteRelationshipsOfDeletedEntities(
        List<Work> works, Func<HealthModelKind, string, Work> get, Func<HealthModelKind, Dictionary<string, JsonObject>> live)
    {
        var deleted = works.Where(work => work.Kind == HealthModelKind.Entities && work.Delete).Select(work => work.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (deleted.Count == 0)
        {
            return;
        }

        foreach (var (name, body) in live(HealthModelKind.Relationships).OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (Ends(body).Any(deleted.Contains) && get(HealthModelKind.Relationships, name) is { Merged: null } work)
            {
                work.Delete = true;
            }
        }
    }

    // The objects of a kind after the build: those the build writes, in manifest order, then the live ones it leaves alone, in name order.
    private static List<(string Name, JsonObject Body)> Remaining(
        HealthModelKind kind, List<Work> works, Dictionary<string, Work> known, Func<HealthModelKind, Dictionary<string, JsonObject>> live) =>
    [
        .. works.Where(work => work.Kind == kind && work.Merged is not null).Select(work => (work.Name, work.Merged!)),
        .. live(kind)
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Where(pair => !known.ContainsKey(Key(kind, pair.Key)))
            .Select(pair => (pair.Key, pair.Value)),
    ];

    // Gives every entity the build writes that has no position one, from the entities and relationships as the build leaves them.
    private static void PlaceEntities(List<Work> works, Dictionary<string, Work> known, Func<HealthModelKind, Dictionary<string, JsonObject>> live)
    {
        var unplaced = works.Where(work => work.Kind == HealthModelKind.Entities && work.Merged is not null && Position(work.Merged) is null).ToList();
        if (unplaced.Count == 0)
        {
            return;
        }

        var entities = Remaining(HealthModelKind.Entities, works, known, live);
        var edges = Remaining(HealthModelKind.Relationships, works, known, live)
            .Select(relationship => (Parent: Text(At(relationship.Body, "properties", "parentEntityName")), Child: Text(At(relationship.Body, "properties", "childEntityName"))))
            .Where(edge => edge.Parent is not null && edge.Child is not null)
            .Select(edge => (edge.Parent!, edge.Child!));
        var placed = entities
            .Select(entity => (entity.Name, Spot: Position(entity.Body)))
            .Where(entity => entity.Spot is not null)
            .ToDictionary(entity => entity.Name, entity => entity.Spot!.Value, StringComparer.OrdinalIgnoreCase);
        var assigned = HealthModelLayout.Assign([.. entities.Select(entity => entity.Name)], edges, placed);
        foreach (var work in unplaced)
        {
            if (assigned.TryGetValue(work.Name, out var spot))
            {
                if (work.Merged!["properties"] is not JsonObject properties)
                {
                    work.Merged["properties"] = properties = new JsonObject();
                }

                properties["canvasPosition"] = new JsonObject { ["x"] = spot.X, ["y"] = spot.Y };
            }
        }
    }

    // What the build does to one object, how risky that is, and what the policy says about it. With the step come the objects
    // it names, which it must be written after and deleted before.
    private static (HealthModelBuildStep Step, IReadOnlySet<string> Refs) Classify(Work work, HealthModelBuildPolicy policy, List<string> problems)
    {
        JsonObject? body = null;
        JsonObject? before;
        try
        {
            before = work.Live is null ? null : HealthModelWire.Writable(work.Kind, work.Live);
            body = work.Delete ? null : HealthModelWire.Writable(work.Kind, work.Merged!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or ArgumentException or InvalidCastException or KeyNotFoundException)
        {
            problems.Add($"{work.Label} is not a valid object: {ex.Message.Split('\n')[0].Trim()}");
            return (new(work.Kind, work.Name, HealthModelBuildAction.Unchanged), new HashSet<string>());
        }

        if (body is null)
        {
            var action = before is null ? HealthModelBuildAction.Unchanged : HealthModelBuildAction.Delete;
            return (Rate(new(work.Kind, work.Name, action, Before: before), policy), References(work.Live));
        }

        // What the service returned for this object and the SDK does not send back is the service's own, whatever it is called.
        var kept = HealthModelJson.Paths(body);
        var returned = HealthModelJson.Paths(work.Live);
        var lost = work.Asked.Where(path => !kept.Contains(path) && !ServiceOwned(path) && !returned.Contains(path)).Order(StringComparer.Ordinal).ToList();
        if (lost.Count > 0)
        {
            problems.Add($"{work.Label}: CloudHealth API {HealthModelApi.Version} has no {string.Join(", ", lost)}. Remove or correct {(lost.Count == 1 ? "it" : "them")}.");
        }

        var changes = before is null ? [] : HealthModelJson.Diff(before, body);
        var step = new HealthModelBuildStep(
            work.Kind,
            work.Name,
            before is null ? HealthModelBuildAction.Create : changes.Count == 0 ? HealthModelBuildAction.Unchanged : HealthModelBuildAction.Update,
            body,
            before,
            changes);
        return (Rate(step, policy), References(body));
    }

    private static bool ServiceOwned(string path)
    {
        var segments = path.Split('.');
        return s_envelope.Contains(segments[0]) || segments.Any(s_serviceOwned.Contains);
    }

    private static HealthModelBuildStep Rate(HealthModelBuildStep step, HealthModelBuildPolicy policy)
    {
        HealthModelBuildOperation? operation = step.Action switch
        {
            HealthModelBuildAction.Create => HealthModelBuildOperation.Create,
            HealthModelBuildAction.Update => HealthModelBuildOperation.Update,
            HealthModelBuildAction.Delete => HealthModelBuildOperation.Delete,
            _ => null,
        };
        if (operation is not { } wanted)
        {
            return step;
        }

        var rated = step with { Risk = HealthModelBuildReview.RiskOf(step.Kind, step.Action, step.Changes ?? []) };
        return policy.Refusal(wanted, step.Kind) is { } refusal
            ? rated with { Action = HealthModelBuildAction.Blocked, Body = null, Error = refusal }
            : rated;
    }

    // Orders the steps (writes first, the referenced before the referencing; then deletes, the referencing before the referenced),
    // finds what each depends on, and deals them into waves.
    private static List<HealthModelBuildStep> Schedule(List<(HealthModelBuildStep Step, IReadOnlySet<string> Refs)> steps)
    {
        var ordered = steps
            .Where(item => item.Step.Action != HealthModelBuildAction.Delete)
            .OrderBy(item => item.Step.Kind)
            .Concat(steps.Where(item => item.Step.Action == HealthModelBuildAction.Delete).OrderByDescending(item => item.Step.Kind))
            .ToList();
        bool Writes(int index) => ordered[index].Step.Action is HealthModelBuildAction.Create or HealthModelBuildAction.Update;
        var model = Enumerable.Range(0, ordered.Count).FirstOrDefault(index => Writes(index) && ordered[index].Step.Kind == HealthModelKind.HealthModel, -1);
        var writes = Enumerable.Range(0, ordered.Count).Where(Writes)
            .ToDictionary(index => Key(ordered[index].Step.Kind, ordered[index].Step.Name), index => index, StringComparer.OrdinalIgnoreCase);
        var dependsOn = new List<int>[ordered.Count];
        var waves = new int[ordered.Count];
        var firstDeleteWave = 0;
        for (var index = 0; index < ordered.Count; index++)
        {
            var (step, refs) = ordered[index];
            var depends = new HashSet<int>();
            if (Writes(index))
            {
                if (model >= 0 && index != model)
                {
                    depends.Add(model);
                }

                depends.UnionWith(refs.Where(writes.ContainsKey).Select(name => writes[name]).Where(other => ordered[other].Step.Kind < step.Kind));
                waves[index] = depends.Select(other => waves[other] + 1).DefaultIfEmpty(0).Max();
                firstDeleteWave = Math.Max(firstDeleteWave, waves[index] + 1);
            }
            else if (step.Action == HealthModelBuildAction.Delete)
            {
                // Nothing is deleted after a write that did not succeed: the write may be what was to take the place of the deleted.
                depends.UnionWith(writes.Values);
                depends.UnionWith(Enumerable.Range(0, index).Where(other => ordered[other].Step.Action == HealthModelBuildAction.Delete
                    && ordered[other].Step.Kind > step.Kind && ordered[other].Refs.Contains(Key(step.Kind, step.Name))));
                waves[index] = Math.Max(firstDeleteWave, depends.Select(other => waves[other] + 1).DefaultIfEmpty(0).Max());
            }

            dependsOn[index] = [.. depends.Order()];
        }

        return [.. ordered.Select((item, index) => item.Step with { DependsOn = dependsOn[index], Wave = waves[index] })];
    }

    // The ID of a plan: a hash of the model, and of every change with the live object it replaces and the object it writes. An edit
    // of the model by someone else changes a live object, so it changes the ID of any plan that touches that object.
    private static string PlanId(string modelId, IReadOnlyList<HealthModelBuildStep> steps, IReadOnlyDictionary<HealthModelKind, Dictionary<string, JsonObject>> live)
    {
        var changes = new JsonArray();
        foreach (var step in steps.Where(step => step.Action != HealthModelBuildAction.Unchanged).OrderBy(step => step.Kind).ThenBy(step => step.Name, StringComparer.OrdinalIgnoreCase))
        {
            JsonNode change = new JsonArray(step.Kind.ToString(), step.Name, step.Action.ToString(), step.Before?.DeepClone(), step.Body?.DeepClone());
            changes.Add(change);
        }

        // A model delete takes every object in the model with it, so the ID stands for those objects too: one added or changed
        // since the preview is one nobody reviewed.
        if (steps.Any(step => step is { Kind: HealthModelKind.HealthModel, Action: HealthModelBuildAction.Delete }))
        {
            foreach (var (kind, objects) in live.Where(pair => pair.Key != HealthModelKind.HealthModel).OrderBy(pair => pair.Key))
            {
                foreach (var (name, body) in objects.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
                {
                    JsonNode cascaded = new JsonArray(kind.ToString(), name, "DeletedWithTheModel", Written(kind, body));
                    changes.Add(cascaded);
                }
            }
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{modelId.ToUpperInvariant()}\n{changes.ToJsonString()}"));
        return Convert.ToHexStringLower(hash)[..16];
    }

    // What the SDK would send for a live object, which leaves out what the service keeps changing, such as a health state; or nothing, for an object it cannot read.
    private static JsonNode? Written(HealthModelKind kind, JsonObject body)
    {
        try
        {
            return HealthModelWire.Writable(kind, body);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or ArgumentException or InvalidCastException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static string Key(HealthModelKind kind, string name) => $"{kind}/{name}";

    // The objects an object names, each as its key.
    private static HashSet<string> References(JsonNode? node)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Collect(node);
        return found;

        void Collect(JsonNode? value)
        {
            if (value is JsonArray items)
            {
                foreach (var item in items)
                {
                    Collect(item);
                }
            }
            else if (value is JsonObject properties)
            {
                foreach (var (key, child) in properties)
                {
                    if (s_references.TryGetValue(key, out var kind) && Text(child) is { } name)
                    {
                        found.Add(Key(kind, name));
                    }
                    else
                    {
                        Collect(child);
                    }
                }
            }
        }
    }

    // The entities a relationship joins.
    private static IEnumerable<string> Ends(JsonNode? relationship) =>
        new[] { Text(At(relationship, "properties", "parentEntityName")), Text(At(relationship, "properties", "childEntityName")) }.OfType<string>();

    private static (double X, double Y)? Position(JsonNode? entity) =>
        At(entity, "properties", "canvasPosition") is JsonObject spot
            && spot["x"] is JsonValue x && x.TryGetValue<double>(out var left)
            && spot["y"] is JsonValue y && y.TryGetValue<double>(out var top)
            ? (left, top)
            : null;

    // The value at a path of property names, or null when the path leaves the objects.
    private static JsonNode? At(JsonNode? node, params string[] path)
    {
        foreach (var name in path)
        {
            node = (node as JsonObject)?[name];
        }

        return node;
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    // One object the build touches: what is live, what the manifest makes of it, and the paths the manifest asked to set.
    private sealed class Work(HealthModelKind kind, string name, JsonObject? live)
    {
        internal HealthModelKind Kind { get; } = kind;

        internal string Name { get; } = name;

        internal JsonObject? Live { get; } = live;

        internal JsonObject? Merged { get; set; }

        internal bool Delete { get; set; }

        internal HashSet<string> Asked { get; } = new(StringComparer.Ordinal);

        internal string Label => $"{HealthModelBuildManifest.Section(Kind)}/{Name}";
    }
}
