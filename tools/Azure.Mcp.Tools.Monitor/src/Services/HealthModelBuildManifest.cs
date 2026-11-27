// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// The desired state a request carries: CloudHealth API objects to create or merge into live ones, patches that edit named
/// objects, and objects to delete. The objects stay JSON, as the caller wrote them, and so do their names: what the API
/// accepts is for the API to say. The health model's own object is named like the model.
/// </summary>
internal sealed record HealthModelBuildManifest(
    IReadOnlyList<(HealthModelKind Kind, string Name, JsonObject Body)> Objects,
    IReadOnlyList<HealthModelBuildPatch> Patches,
    IReadOnlyList<(HealthModelKind Kind, string Name)> Deletes)
{
    internal const int MaxLength = 1_000_000;
    internal const int MaxObjects = 1_000;
    internal const int MaxEdits = 10_000;
    private const int MaxDepth = 64;
    private const int MaxErrors = 8;

    /// <summary>The manifest section that carries a kind of object, and the kind in an item of the result: the kind's name in camelCase.</summary>
    internal static string Section(HealthModelKind kind) => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..];

    /// <summary>Reads a manifest. Throws an <see cref="ArgumentException"/> that names every mistake, up to a few, so one retry can fix them all.</summary>
    internal static HealthModelBuildManifest Parse(string json, string healthModel)
    {
        var errors = new List<string>();
        var objects = new List<(HealthModelKind, string, JsonObject)>();
        var patches = new List<HealthModelBuildPatch>();
        var deletes = new List<(HealthModelKind, string)>();
        var written = new HashSet<(HealthModelKind, string)>(new NameComparer());
        JsonObject? root = null;
        if (json.Length > MaxLength)
        {
            errors.Add($"the manifest has {json.Length} characters; the limit is {MaxLength}. Split it into several builds.");
        }
        else
        {
            try
            {
                root = JsonNode.Parse(json, documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false, MaxDepth = MaxDepth }) as JsonObject;
                if (root is null)
                {
                    errors.Add("the manifest must be a JSON object.");
                }
            }
            catch (JsonException ex)
            {
                errors.Add($"the manifest is not JSON: {ex.Message.Split('\n')[0].Trim()}");
            }
        }

        foreach (var (key, value) in root ?? new JsonObject())
        {
            switch (key)
            {
                case "healthModel":
                    AddObject(HealthModelKind.HealthModel, healthModel, value);
                    break;
                case "patches":
                    AddPatches(value);
                    break;
                case "delete":
                    AddDeletes(value);
                    break;
                default:
                    if (TryChild(key, out var kind))
                    {
                        AddObjects(kind, value);
                    }
                    else
                    {
                        errors.Add($"'{key}' is not a manifest section. Sections: {string.Join(", ", Enum.GetValues<HealthModelKind>().Select(Section))}, patches, delete.");
                    }

                    break;
            }
        }

        var named = objects.Count + deletes.Count + patches.Sum(patch => patch.Names.Count);
        if (named > MaxObjects)
        {
            errors.Add($"the manifest names {named} objects; the limit is {MaxObjects}. Split it into several builds.");
        }

        var edits = patches.Sum(patch => (long)patch.Names.Count * (patch.Set.Count + patch.Remove.Count));
        if (edits > MaxEdits)
        {
            errors.Add($"the patches make {edits} edits, one for each name and pointer; the limit is {MaxEdits}. Split it into several builds.");
        }

        if (deletes.Any(delete => delete.Item1 == HealthModelKind.HealthModel) && (objects.Count > 0 || patches.Count > 0 || deletes.Count > 1))
        {
            errors.Add("delete.healthModel deletes the model with everything in it, so it cannot go with anything else.");
        }

        foreach (var clash in objects.Select(item => (item.Item1, item.Item2)).Intersect(deletes, new NameComparer()))
        {
            errors.Add($"{Section(clash.Item1)}/{clash.Item2} is both written and deleted.");
        }

        if (errors.Count > 0)
        {
            throw new ArgumentException("Invalid --manifest: " + string.Join(' ', errors.Take(MaxErrors)) + (errors.Count > MaxErrors ? $" ({errors.Count - MaxErrors} more)" : string.Empty));
        }

        return new(objects, patches, deletes);

        void AddObject(HealthModelKind kind, string name, JsonNode? value)
        {
            if (value is JsonObject body)
            {
                objects.Add((kind, name, body));
            }
            else
            {
                errors.Add($"{Section(kind)} must be an object.");
            }
        }

        void AddObjects(HealthModelKind kind, JsonNode? value)
        {
            if (value is not JsonArray array)
            {
                errors.Add($"{Section(kind)} must be an array of objects with a name.");
                return;
            }

            foreach (var (item, index) in array.Select((item, index) => (item, index)))
            {
                if (item is JsonObject body && Text(body["name"]) is { Length: > 0 } name)
                {
                    if (!written.Add((kind, name)))
                    {
                        errors.Add($"{Section(kind)}/{name} is in the manifest twice.");
                    }

                    objects.Add((kind, name, body));
                }
                else
                {
                    errors.Add($"{Section(kind)}[{index}] must be an object with a name.");
                }
            }
        }

        void AddPatches(JsonNode? value)
        {
            if (value is not JsonArray array)
            {
                errors.Add("patches must be an array of {kind, names, set, remove}.");
                return;
            }

            foreach (var (item, index) in array.Select((item, index) => (item, index)))
            {
                if (item is JsonObject patch
                    && Text(patch["kind"]) is { } section && TryChild(section, out var kind)
                    && patch["names"] is JsonArray { Count: > 0 } names && names.All(name => Text(name) is { Length: > 0 })
                    && patch["set"] is null or JsonObject
                    && (patch["remove"] is null || (patch["remove"] is JsonArray removals && removals.All(pointer => Text(pointer) is not null)))
                    && patch.All(property => property.Key is "kind" or "names" or "set" or "remove"))
                {
                    var set = (patch["set"] as JsonObject ?? new JsonObject()).Select(property => (property.Key, property.Value)).ToList();
                    var remove = (patch["remove"] as JsonArray ?? new JsonArray()).Select(pointer => Text(pointer)!).ToList();
                    var pointers = set.Select(entry => entry.Key).Concat(remove).ToList();
                    if (pointers.Count > 0 && pointers.All(pointer => pointer.StartsWith('/')))
                    {
                        // A pointer is followed one object per segment, so it is no deeper than a manifest may be.
                        if (pointers.Any(pointer => pointer.Count(character => character == '/') > MaxDepth))
                        {
                            errors.Add($"patches[{index}] has a pointer of more than {MaxDepth} segments.");
                            continue;
                        }

                        patches.Add(new(kind, [.. names.Select(name => Text(name)!).Distinct(StringComparer.OrdinalIgnoreCase)], set, remove));
                        continue;
                    }
                }

                errors.Add($"patches[{index}] must be {{kind: one of {string.Join(", ", ChildSections())}, names: [exact object names], set: {{\"/json/pointer\": value}}, remove: [\"/json/pointer\"]}} with at least one of set and remove.");
            }
        }

        void AddDeletes(JsonNode? value)
        {
            if (value is not JsonObject sections)
            {
                errors.Add("delete must be an object such as {entities: [names]} or {healthModel: true}.");
                return;
            }

            foreach (var (key, names) in sections)
            {
                if (key == "healthModel" && names is JsonValue flag && flag.TryGetValue<bool>(out var wanted))
                {
                    if (wanted)
                    {
                        deletes.Add((HealthModelKind.HealthModel, healthModel));
                    }
                }
                else if (TryChild(key, out var kind) && names is JsonArray list && list.All(name => Text(name) is { Length: > 0 }))
                {
                    deletes.AddRange(list.Select(name => (kind, Text(name)!)));
                }
                else
                {
                    errors.Add($"delete.{key} must be an array of names of {key}, or for healthModel true.");
                }
            }
        }
    }

    /// <summary>The section names of every kind but the model, which has no name of its own.</summary>
    internal static IEnumerable<string> ChildSections() => Enum.GetValues<HealthModelKind>().Where(kind => kind != HealthModelKind.HealthModel).Select(Section);

    internal static bool TryChild(string section, out HealthModelKind kind) => TryName(section, out kind) && kind != HealthModelKind.HealthModel;

    /// <summary>The value of an enum by its name, in any casing. Nothing else is a name: not a number, nor a list of names.</summary>
    internal static bool TryName<T>(string text, out T value) where T : struct, Enum
    {
        foreach (var name in Enum.GetNames<T>())
        {
            if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
            {
                value = Enum.Parse<T>(name);
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private sealed class NameComparer : IEqualityComparer<(HealthModelKind, string)>
    {
        public bool Equals((HealthModelKind, string) x, (HealthModelKind, string) y) =>
            x.Item1 == y.Item1 && string.Equals(x.Item2, y.Item2, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((HealthModelKind, string) value) => HashCode.Combine(value.Item1, value.Item2.ToUpperInvariant());
    }
}
