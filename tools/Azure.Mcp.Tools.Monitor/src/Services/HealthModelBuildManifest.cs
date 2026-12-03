// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Stores parsed build actions. The record keeps resource bodies as CloudHealth SDK JSON until the build runs.</summary>
internal sealed record HealthModelBuildManifest(
    IReadOnlyList<(HealthModelKind Kind, string Name, JsonObject Body)> Writes,
    IReadOnlyList<(HealthModelKind Kind, string Name)> Deletes)
{
    internal const int MaxLength = 1_000_000;
    internal const int MaxNamed = 1_000;
    private const int MaxDepth = 64;
    private const int MaxErrors = 8;

    private static readonly Dictionary<string, HealthModelKind> s_kinds = Enum.GetValues<HealthModelKind>().ToDictionary(Section, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the manifest section and result kind for a resource kind.</summary>
    internal static string Section(HealthModelKind kind) => kind switch
    {
        HealthModelKind.HealthModel => "model",
        HealthModelKind.AuthenticationSettings => "authenticationSettings",
        HealthModelKind.SignalDefinitions => "signalDefinitions",
        HealthModelKind.Entities => "entities",
        HealthModelKind.DiscoveryRules => "discoveryRules",
        HealthModelKind.Relationships => "relationships",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The health model resource kind is unknown."),
    };

    /// <summary>Returns a case-insensitive resource key from its section and name.</summary>
    internal static string Key(HealthModelKind kind, string name) => $"{Section(kind)}/{name.ToLowerInvariant()}";

    internal static ArgumentException Invalid(IReadOnlyList<string> mistakes) =>
        new("The --manifest value is invalid. " + string.Join(' ', mistakes.Take(MaxErrors)) + (mistakes.Count > MaxErrors ? $" ({mistakes.Count - MaxErrors} more)" : string.Empty));

    internal static HealthModelBuildManifest Parse(string json, string healthModel)
    {
        var mistakes = new List<string>();
        var writes = new List<(HealthModelKind, string, JsonObject)>();
        var deletes = new List<(HealthModelKind, string)>();
        var sections = new HashSet<string>(StringComparer.Ordinal);
        var written = new HashSet<string>(StringComparer.Ordinal);
        var deleted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (section, value) in Root(json, mistakes) ?? [])
        {
            var sectionKey = section.ToLowerInvariant();
            if (!sections.Add(sectionKey))
            {
                var sectionName = s_kinds.TryGetValue(sectionKey, out var duplicateKind) ? Section(duplicateKind) : sectionKey;
                mistakes.Add($"'{sectionName}' is in the manifest twice.");
                continue;
            }

            if (section.Equals("delete", StringComparison.OrdinalIgnoreCase))
            {
                AddDeletes(value, deletes, deleted, mistakes);
            }
            else if (!s_kinds.TryGetValue(section, out var kind))
            {
                mistakes.Add($"'{section}' is not a manifest section. The valid sections are {string.Join(", ", s_kinds.Keys)} and delete.");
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
            mistakes.Add($"The manifest names {written.Count + deleted.Count} resources. The limit is {MaxNamed}. Split the manifest into smaller builds.");
        }

        mistakes.AddRange(written.Where(deleted.Contains).Select(key => $"The manifest requests both a write and a delete for {key}."));
        return mistakes.Count > 0 ? throw Invalid(mistakes) : new(writes, deletes);
    }

    private static JsonObject? Root(string json, List<string> mistakes)
    {
        if (json.Length > MaxLength)
        {
            mistakes.Add($"The manifest contains {json.Length} characters. The limit is {MaxLength}. Split the manifest into smaller builds.");
            return null;
        }

        try
        {
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false, MaxDepth = MaxDepth };
            if (JsonNode.Parse(json, documentOptions: options) is JsonObject root)
            {
                return root;
            }

            mistakes.Add("The manifest must be a JSON object.");
        }
        catch (JsonException ex)
        {
            mistakes.Add($"The manifest contains invalid JSON: {ex.Message.Split('\n')[0].Trim()}");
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
            mistakes.Add("The model section must be an object.");
        }
    }

    private static void AddWrites(HealthModelKind kind, JsonNode? value, List<(HealthModelKind, string, JsonObject)> writes, HashSet<string> written, List<string> mistakes)
    {
        if (value is not JsonArray array)
        {
            mistakes.Add($"The {Section(kind)} section must contain an array of objects. Each object must have a name.");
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
                mistakes.Add($"The {Section(kind)}[{index}] entry must be an object with a name.");
            }
        }
    }

    private static void AddDeletes(JsonNode? value, List<(HealthModelKind, string)> deletes, HashSet<string> deleted, List<string> mistakes)
    {
        if (value is not JsonObject kinds)
        {
            mistakes.Add("The delete property must be an object, such as {entities: [names]}.");
            return;
        }

        foreach (var (section, names) in kinds)
        {
            if (!s_kinds.TryGetValue(section, out var kind) || kind == HealthModelKind.HealthModel)
            {
                mistakes.Add($"The delete.{section} property does not identify a resource kind that can be deleted. The valid kinds are {string.Join(", ", s_kinds.Where(pair => pair.Value != HealthModelKind.HealthModel).Select(pair => pair.Key))}.");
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
                mistakes.Add($"The delete.{section} property must be an array of names.");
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
