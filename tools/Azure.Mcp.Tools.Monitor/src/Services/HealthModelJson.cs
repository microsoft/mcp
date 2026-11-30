// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// The calculations a build makes on CloudHealth API resources as JSON: merge and the paths of the values. They know no property
/// of any resource, so a new field of the API needs no change here, and they walk with a stack of their own, so a deep resource
/// does not need a frame for each level. No I/O.
/// </summary>
internal static class HealthModelJson
{
    /// <summary>
    /// A copy of <paramref name="live"/> (an empty object when there is none) with <paramref name="desired"/> merged in, as RFC 7396
    /// defines it: objects merge by property, null removes a property and any other value, an array too, replaces. A property
    /// whose name is a resource ID merges into the one with that ID in any casing. Neither argument is modified.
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
                    // An object over a value that is not one starts from an empty object, so the nulls inside it remove nothing.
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

    /// <summary>The paths of the values in a resource, array elements left out, so a value that is in some array element counts once. Nulls and empty containers are not values.</summary>
    internal static HashSet<string> Paths(JsonNode? node)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<(string Path, JsonNode? Node)>([(string.Empty, node)]);
        while (pending.TryPop(out var current))
        {
            switch (current.Node)
            {
                case JsonObject properties:
                    foreach (var (key, value) in properties)
                    {
                        pending.Push((current.Path.Length == 0 ? key : $"{current.Path}.{key}", value));
                    }

                    break;
                case JsonArray items:
                    foreach (var item in items)
                    {
                        pending.Push((current.Path, item));
                    }

                    break;
                case JsonValue when current.Path.Length > 0:
                    paths.Add(current.Path);
                    break;
            }
        }

        return paths;
    }

    // A property named by a resource ID, such as a user-assigned identity, is the same property however the ID is cased: Azure
    // returns IDs in its own casing. Such a key is the live object's key when it has one that differs only in case.
    private static string LiveKey(JsonObject live, string key) =>
        key.StartsWith('/') && !live.ContainsKey(key)
            ? live.Select(property => property.Key).FirstOrDefault(existing => string.Equals(existing, key, StringComparison.OrdinalIgnoreCase)) ?? key
            : key;
}
