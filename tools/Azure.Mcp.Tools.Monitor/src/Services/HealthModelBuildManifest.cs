// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Contains the parsed manifest. Each write body is an element of <see cref="Document"/>, thus the manifest must stay open while the build runs.</summary>
internal sealed record HealthModelBuildManifest(
    JsonDocument Document,
    IReadOnlyList<(HealthModelResourceType Type, string Name, JsonElement Body)> Writes,
    IReadOnlyList<(HealthModelResourceType Type, string Name)> Deletes) : IDisposable
{
    internal const int MaxLength = 1_000_000;
    internal const int MaxNamed = 1_000;
    private const int MaxDepth = 64;
    private const int MaxErrors = 8;

    // The manifest has a section for each child resource type. The health model itself has no section.
    private static readonly Dictionary<string, HealthModelResourceType> s_types = Enum.GetValues<HealthModelResourceType>()
        .Where(type => type != HealthModelResourceType.HealthModel)
        .ToDictionary(Section, StringComparer.OrdinalIgnoreCase);

    public void Dispose() => Document.Dispose();

    /// <summary>Returns the manifest section of a resource type. The result also uses this name. The health model has the name "model".</summary>
    internal static string Section(HealthModelResourceType type) => type switch
    {
        HealthModelResourceType.HealthModel => "model",
        _ when Enum.IsDefined(type) => JsonNamingPolicy.CamelCase.ConvertName(type.ToString()),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "The health model resource type is unknown."),
    };

    /// <summary>Returns the key of a resource from its section and name. Azure resource names are not case-sensitive, thus the key is in lowercase.</summary>
    internal static string Key(HealthModelResourceType type, string name) => $"{Section(type)}/{name.ToLowerInvariant()}";

    internal static ArgumentException Invalid(IReadOnlyList<string> mistakes) =>
        new("The --manifest value is invalid. " + string.Join(' ', mistakes.Take(MaxErrors)) + (mistakes.Count > MaxErrors ? $" ({mistakes.Count - MaxErrors} more)" : string.Empty));

    internal static HealthModelBuildManifest Parse(string json)
    {
        var mistakes = new List<string>();
        if (Root(json, mistakes) is not { } doc)
        {
            throw Invalid(mistakes);
        }

        var writes = new List<(HealthModelResourceType, string, JsonElement)>();
        var deletes = new List<(HealthModelResourceType, string)>();
        var sections = new HashSet<string>(StringComparer.Ordinal);
        var written = new HashSet<string>(StringComparer.Ordinal);
        var deleted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in doc.RootElement.EnumerateObject())
        {
            var sectionKey = property.Name.ToLowerInvariant();
            if (!sections.Add(sectionKey))
            {
                var sectionName = s_types.TryGetValue(sectionKey, out var duplicateType) ? Section(duplicateType) : sectionKey;
                mistakes.Add($"'{sectionName}' is in the manifest twice.");
                continue;
            }

            if (property.Name.Equals("delete", StringComparison.OrdinalIgnoreCase))
            {
                AddDeletes(property.Value, deletes, deleted, mistakes);
            }
            else if (!s_types.TryGetValue(property.Name, out var type))
            {
                mistakes.Add($"'{property.Name}' is not a manifest section. The valid sections are {string.Join(", ", s_types.Keys)}, and delete.");
            }
            else
            {
                AddWrites(type, property.Value, writes, written, mistakes);
            }
        }

        if (written.Count + deleted.Count > MaxNamed)
        {
            mistakes.Add($"The manifest names {written.Count + deleted.Count} resources. The limit is {MaxNamed}. Split the manifest into smaller builds.");
        }

        mistakes.AddRange(written.Where(deleted.Contains).Select(key => $"The manifest requests both a write and a delete for {key}."));
        if (mistakes.Count > 0)
        {
            doc.Dispose();
            throw Invalid(mistakes);
        }

        return new(doc, writes, deletes);
    }

    private static JsonDocument? Root(string json, List<string> mistakes)
    {
        if (json.Length > MaxLength)
        {
            mistakes.Add($"The manifest contains {json.Length} characters. The limit is {MaxLength}. Split the manifest into smaller builds.");
            return null;
        }

        try
        {
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false, MaxDepth = MaxDepth };
            var doc = JsonDocument.Parse(json, options);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                return doc;
            }

            doc.Dispose();
            mistakes.Add("The manifest must be a JSON object.");
        }
        catch (JsonException ex)
        {
            mistakes.Add($"The manifest contains invalid JSON: {ex.Message.Split('\n')[0].Trim()}");
        }

        return null;
    }

    private static void AddWrites(HealthModelResourceType type, JsonElement value, List<(HealthModelResourceType, string, JsonElement)> writes, HashSet<string> written, List<string> mistakes)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            mistakes.Add($"The {Section(type)} section must contain an array of objects. Each object must have a name.");
            return;
        }

        foreach (var (index, item) in value.EnumerateArray().Index())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var nameValue) && Text(nameValue) is { Length: > 0 } name)
            {
                writes.Add((type, name, item));
                AddKey(Key(type, name), written, mistakes);
            }
            else
            {
                mistakes.Add($"The {Section(type)}[{index}] entry must be an object with a name.");
            }
        }
    }

    private static void AddDeletes(JsonElement value, List<(HealthModelResourceType, string)> deletes, HashSet<string> deleted, List<string> mistakes)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            mistakes.Add("The delete property must be an object, such as {entities: [names]}.");
            return;
        }

        var types = new HashSet<HealthModelResourceType>();
        foreach (var property in value.EnumerateObject())
        {
            if (!s_types.TryGetValue(property.Name, out var type))
            {
                mistakes.Add($"The delete.{property.Name} property does not identify a resource type that the build can delete. The valid types are {string.Join(", ", s_types.Keys)}.");
            }
            else if (!types.Add(type))
            {
                mistakes.Add($"'delete.{Section(type)}' is in the manifest twice.");
            }
            else if (property.Value.ValueKind == JsonValueKind.Array && property.Value.EnumerateArray().All(name => Text(name) is { Length: > 0 }))
            {
                foreach (var name in property.Value.EnumerateArray())
                {
                    deletes.Add((type, name.GetString()!));
                    AddKey(Key(type, name.GetString()!), deleted, mistakes);
                }
            }
            else
            {
                mistakes.Add($"The delete.{property.Name} property must be an array of names.");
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

    private static string? Text(JsonElement element) => element.ValueKind == JsonValueKind.String ? element.GetString() : null;
}
