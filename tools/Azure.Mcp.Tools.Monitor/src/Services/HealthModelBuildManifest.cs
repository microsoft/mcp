// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// What a request asks for: CloudHealth API resources to create or merge into live ones, and names of resources to delete.
/// The resources stay JSON, as the caller wrote them, and so do their names: what the API accepts is for the API to say.
/// The health model's own resource is named like the model.
/// </summary>
internal sealed record HealthModelBuildManifest(
    IReadOnlyList<(HealthModelKind Kind, string Name, JsonObject Body)> Writes,
    IReadOnlyList<(HealthModelKind Kind, string Name)> Deletes)
{
    internal const int MaxLength = 1_000_000;
    internal const int MaxNamed = 1_000;
    private const int MaxDepth = 64;
    private const int MaxErrors = 8;

    private static readonly Dictionary<string, HealthModelKind> s_kinds = Enum.GetValues<HealthModelKind>().ToDictionary(Section, StringComparer.OrdinalIgnoreCase);

    /// <summary>The manifest section that carries a kind of resource, and the kind in the result: the kind's name in camelCase.</summary>
    internal static string Section(HealthModelKind kind) => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..];

    /// <summary>A resource as one text: its section and name. Two names that differ only in case are the same resource.</summary>
    internal static string Key(HealthModelKind kind, string name) => $"{Section(kind)}/{name}";

    /// <summary>The error for mistakes in a manifest, which names up to a few of them so that one retry can fix them all.</summary>
    internal static ArgumentException Invalid(IReadOnlyList<string> mistakes) =>
        new("Invalid --manifest: " + string.Join(' ', mistakes.Take(MaxErrors)) + (mistakes.Count > MaxErrors ? $" ({mistakes.Count - MaxErrors} more)" : string.Empty));

    /// <summary>Reads a manifest. Throws an <see cref="ArgumentException"/> that names every mistake, up to a few.</summary>
    internal static HealthModelBuildManifest Parse(string json, string healthModel)
    {
        var mistakes = new List<string>();
        var writes = new List<(HealthModelKind, string, JsonObject)>();
        var deletes = new List<(HealthModelKind, string)>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var deleted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (section, value) in Root(json, mistakes) ?? [])
        {
            if (section.Equals("delete", StringComparison.OrdinalIgnoreCase))
            {
                AddDeletes(value, deletes, deleted, mistakes);
            }
            else if (!s_kinds.TryGetValue(section, out var kind))
            {
                mistakes.Add($"'{section}' is not a manifest section. Sections: {string.Join(", ", s_kinds.Keys)}, delete.");
            }
            else if (kind == HealthModelKind.HealthModel)
            {
                AddModel(value, healthModel, writes, mistakes);
            }
            else
            {
                AddWrites(kind, value, writes, written, mistakes);
            }
        }

        if (written.Count + deleted.Count > MaxNamed)
        {
            mistakes.Add($"the manifest names {written.Count + deleted.Count} resources; the limit is {MaxNamed}. Split it into several builds.");
        }

        mistakes.AddRange(written.Where(deleted.Contains).Select(key => $"{key} is both written and deleted."));
        return mistakes.Count > 0 ? throw Invalid(mistakes) : new(writes, deletes);
    }

    private static JsonObject? Root(string json, List<string> mistakes)
    {
        if (json.Length > MaxLength)
        {
            mistakes.Add($"the manifest has {json.Length} characters; the limit is {MaxLength}. Split it into several builds.");
            return null;
        }

        try
        {
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false, MaxDepth = MaxDepth };
            if (JsonNode.Parse(json, documentOptions: options) is JsonObject root)
            {
                return root;
            }

            mistakes.Add("the manifest must be a JSON object.");
        }
        catch (JsonException ex)
        {
            mistakes.Add($"the manifest is not JSON: {ex.Message.Split('\n')[0].Trim()}");
        }

        return null;
    }

    private static void AddModel(JsonNode? value, string healthModel, List<(HealthModelKind, string, JsonObject)> writes, List<string> mistakes)
    {
        if (value is JsonObject body)
        {
            writes.Add((HealthModelKind.HealthModel, healthModel, body));
        }
        else
        {
            mistakes.Add("healthModel must be an object.");
        }
    }

    private static void AddWrites(HealthModelKind kind, JsonNode? value, List<(HealthModelKind, string, JsonObject)> writes, HashSet<string> written, List<string> mistakes)
    {
        if (value is not JsonArray array)
        {
            mistakes.Add($"{Section(kind)} must be an array of objects with a name.");
            return;
        }

        for (var index = 0; index < array.Count; index++)
        {
            if (array[index] is JsonObject body && Text(body["name"]) is { Length: > 0 } name)
            {
                writes.Add((kind, name, body));
                AddKey(Key(kind, name), written, mistakes);
            }
            else
            {
                mistakes.Add($"{Section(kind)}[{index}] must be an object with a name.");
            }
        }
    }

    private static void AddDeletes(JsonNode? value, List<(HealthModelKind, string)> deletes, HashSet<string> deleted, List<string> mistakes)
    {
        if (value is not JsonObject kinds)
        {
            mistakes.Add("delete must be an object such as {entities: [names]}.");
            return;
        }

        foreach (var (section, names) in kinds)
        {
            if (!s_kinds.TryGetValue(section, out var kind) || kind == HealthModelKind.HealthModel)
            {
                mistakes.Add($"delete.{section} is not a kind of resource that can be deleted. Kinds: {string.Join(", ", s_kinds.Where(pair => pair.Value != HealthModelKind.HealthModel).Select(pair => pair.Key))}.");
            }
            else if (names is JsonArray list && list.All(name => Text(name) is { Length: > 0 }))
            {
                foreach (var name in list.Select(Text))
                {
                    deletes.Add((kind, name!));
                    AddKey(Key(kind, name!), deleted, mistakes);
                }
            }
            else
            {
                mistakes.Add($"delete.{section} must be an array of names.");
            }
        }
    }

    private static void AddKey(string key, HashSet<string> keys, List<string> mistakes)
    {
        if (!keys.Add(key))
        {
            mistakes.Add($"{key} is in the manifest twice.");
        }
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
