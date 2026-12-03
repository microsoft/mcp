// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Merges CloudHealth JSON and returns value paths. The methods use an iterative stack to process deep objects.</summary>
internal static class HealthModelJson
{
    /// <summary>
    /// Returns a copy of <paramref name="live"/> with <paramref name="desired"/> merged into it. The method uses an empty
    /// object when <paramref name="live"/> is null. It applies RFC 7396 rules. Object properties merge. A null value removes
    /// its property. Any other value, including an array, replaces the current value. Resource ID property names match without
    /// case sensitivity. The method does not modify either argument.
    /// </summary>
    internal static JsonObject Merge(JsonObject? live, JsonObject desired)
    {
        var merged = (JsonObject?)live?.DeepClone() ?? new JsonObject();
        var pending = new Stack<(JsonObject Target, JsonObject Desired)>([(merged, desired)]);
        while (pending.TryPop(out var pair))
        {
            foreach (var (asked, value) in pair.Desired)
            {
                var key = LiveKey(pair.Target, asked);
                if (value is null)
                {
                    pair.Target.Remove(key);
                }
                else if (value is JsonObject child)
                {
                    // A new object starts empty. The merge ignores its null child values.
                    if (pair.Target[key] is not JsonObject target)
                    {
                        pair.Target[key] = target = new JsonObject();
                    }

                    pending.Push((target, child));
                }
                else
                {
                    pair.Target[key] = value.DeepClone();
                }
            }
        }

        return merged;
    }

    /// <summary>
    /// Returns value paths in a resource. The method omits array indexes, so a value in any array item contributes one path.
    /// It omits null values and empty containers unless <paramref name="includeEmpty"/> is true.
    /// </summary>
    internal static HashSet<string> Paths(JsonNode? node, bool includeEmpty = false)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<(string Path, JsonNode? Node)>([(string.Empty, node)]);
        while (pending.TryPop(out var current))
        {
            switch (current.Node)
            {
                case JsonObject properties:
                    if (includeEmpty && properties.Count == 0 && current.Path.Length > 0)
                    {
                        paths.Add(current.Path);
                    }

                    foreach (var (key, value) in properties)
                    {
                        pending.Push((current.Path.Length == 0 ? key : $"{current.Path}.{key}", value));
                    }

                    break;
                case JsonArray items:
                    if (includeEmpty && items.Count == 0 && current.Path.Length > 0)
                    {
                        paths.Add(current.Path);
                    }

                    foreach (var item in items)
                    {
                        pending.Push((current.Path, item));
                    }

                    break;
                case JsonValue when current.Path.Length > 0:
                    paths.Add(current.Path);
                    break;
                case null when includeEmpty && current.Path.Length > 0:
                    paths.Add(current.Path);
                    break;
            }
        }

        return paths;
    }

    // Azure can return resource ID property names with different casing.
    private static string LiveKey(JsonObject live, string key) =>
        key.StartsWith('/') && !live.ContainsKey(key)
            ? live.Select(property => property.Key).FirstOrDefault(existing => string.Equals(existing, key, StringComparison.OrdinalIgnoreCase)) ?? key
            : key;
}
