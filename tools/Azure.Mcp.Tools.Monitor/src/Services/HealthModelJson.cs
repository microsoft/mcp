// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// The calculations a build makes on CloudHealth API objects as JSON: merge, edit at a pointer, diff. They know no property
/// of any object, so a new field of the API needs no change here. No I/O.
/// </summary>
internal static class HealthModelJson
{
    /// <summary>
    /// <paramref name="target"/> with <paramref name="patch"/> merged in, as RFC 7396 defines it: objects merge by property, null
    /// removes a property and any other value replaces. Arrays of objects that all have a "name", such as signals, merge by
    /// name instead: a named element merges into the one with that name, and a new name is appended. A property whose name is a
    /// resource ID merges into the one with that ID in any casing. Neither argument is modified.
    /// For example, merging {"signals":[{"name":"a","threshold":9}]} into {"signals":[{"name":"a","threshold":1,"unit":"x"},{"name":"b"}]}
    /// gives {"signals":[{"name":"a","threshold":9,"unit":"x"},{"name":"b"}]}.
    /// </summary>
    internal static JsonNode Merge(JsonNode? target, JsonNode patch)
    {
        switch (patch)
        {
            case JsonObject patchObject:
                var merged = target is JsonObject targetObject ? (JsonObject)targetObject.DeepClone() : new JsonObject();
                foreach (var (asked, value) in patchObject)
                {
                    var key = LiveKey(merged, asked);
                    if (value is null)
                    {
                        merged.Remove(key);
                    }
                    else
                    {
                        merged[key] = Merge(merged[key], value);
                    }
                }

                return merged;
            case JsonArray patchArray when target is JsonArray targetArray && IsNamed(patchArray) && IsNamed(targetArray):
                var elements = (JsonArray)targetArray.DeepClone();
                foreach (var element in patchArray)
                {
                    var index = NamedPosition(elements, Name(element)!);
                    if (index < 0)
                    {
                        elements.Add(element!.DeepClone());
                    }
                    else
                    {
                        elements[index] = Merge(elements[index], element!);
                    }
                }

                return elements;
            default:
                return patch.DeepClone();
        }
    }

    /// <summary>
    /// Sets, or with <paramref name="remove"/> removes, the value a JSON Pointer (RFC 6901) names in <paramref name="root"/>, which is
    /// modified. A segment that meets an array is the name of an element, or its position. Setting creates the objects on the way
    /// that are missing, and adds an object under a new name to an array; removing what is not there does nothing, so an edit can
    /// be repeated. Returns what is wrong with the pointer, or null. <paramref name="path"/> is the dotted path of the place,
    /// array elements left out, as <see cref="Paths"/> writes it.
    /// For example, "/properties/signals/cpu/threshold" names the threshold of the signal called cpu.
    /// </summary>
    internal static string? Edit(JsonObject root, string pointer, JsonNode? value, bool remove, out string path)
    {
        var segments = pointer.Split('/').Skip(1).Select(segment => segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)).ToArray();
        var keys = new List<string>();
        string? problem = segments.Length == 0 ? $"'{pointer}' names the whole object, not a value in it." : null;
        JsonNode current = root;
        for (var index = 0; index < segments.Length && problem is null; index++)
        {
            var segment = segments[index];
            var last = index == segments.Length - 1;
            JsonNode? next = null;
            if (current is JsonObject properties)
            {
                keys.Add(segment);
                if (!last)
                {
                    next = properties[segment];
                    if (next is null && !remove)
                    {
                        properties[segment] = next = new JsonObject();
                    }
                }
                else if (remove)
                {
                    properties.Remove(segment);
                }
                else
                {
                    properties[segment] = value?.DeepClone();
                }
            }
            else if (current is JsonArray elements)
            {
                var position = Position(elements, segment);
                if (!last)
                {
                    next = position < 0 ? null : elements[position];
                    problem = next is null && !remove ? $"'{pointer}' finds no element '{segment}'." : null;
                }
                else if (remove)
                {
                    if (position >= 0)
                    {
                        elements.RemoveAt(position);
                    }
                }
                else if (position >= 0)
                {
                    elements[position] = value?.DeepClone();
                }
                else if (value is JsonObject element)
                {
                    var added = (JsonObject)element.DeepClone();
                    if (added["name"] is null)
                    {
                        added["name"] = segment;
                    }

                    elements.Add((JsonNode)added);
                }
                else
                {
                    problem = $"'{pointer}' finds no element '{segment}', and only an object can be added to an array.";
                }
            }
            else
            {
                problem = $"'{pointer}' passes through a plain value before '{segment}'.";
            }

            if (next is null)
            {
                break;
            }

            current = next;
        }

        path = string.Join('.', keys);
        return problem;
    }

    /// <summary>
    /// The values that differ between two objects, each at its path. Arrays of named objects, such as signals, compare by name, so a
    /// path reads signals[cpu].threshold and an element added or removed is one change at signals[cpu]. Other arrays of the same
    /// length compare by position; any other array change is one change.
    /// </summary>
    internal static List<HealthModelBuildChange> Diff(JsonNode? before, JsonNode? after)
    {
        var changes = new List<HealthModelBuildChange>();
        Diff(string.Empty, before, after, changes);
        return changes;
    }

    private static void Diff(string path, JsonNode? before, JsonNode? after, List<HealthModelBuildChange> changes)
    {
        if (before is JsonObject beforeObject && after is JsonObject afterObject)
        {
            foreach (var key in beforeObject.Select(property => property.Key).Union(afterObject.Select(property => property.Key)))
            {
                var keyPath = path.Length == 0 ? key : $"{path}.{key}";

                // An entry named by a resource ID, such as a user-assigned identity, says something by being there, however empty its value.
                if (key.StartsWith('/') && beforeObject.ContainsKey(key) != afterObject.ContainsKey(key))
                {
                    changes.Add(new(keyPath, ToElement(beforeObject[key]), ToElement(afterObject[key])));
                }
                else
                {
                    Diff(keyPath, beforeObject[key], afterObject[key], changes);
                }
            }
        }
        else if (before is JsonArray beforeNamed && after is JsonArray afterNamed && beforeNamed.Count + afterNamed.Count > 0
            && (beforeNamed.Count == 0 || IsNamed(beforeNamed)) && (afterNamed.Count == 0 || IsNamed(afterNamed)))
        {
            foreach (var name in beforeNamed.Select(Name).Union(afterNamed.Select(Name), StringComparer.Ordinal))
            {
                var was = NamedPosition(beforeNamed, name!);
                var now = NamedPosition(afterNamed, name!);
                Diff($"{path}[{name}]", was < 0 ? null : beforeNamed[was], now < 0 ? null : afterNamed[now], changes);
            }
        }
        else if (before is JsonArray beforeArray && after is JsonArray afterArray && beforeArray.Count == afterArray.Count)
        {
            for (var index = 0; index < beforeArray.Count; index++)
            {
                Diff($"{path}[{index}]", beforeArray[index], afterArray[index], changes);
            }
        }
        else if (!(Blank(before) && Blank(after)) && !JsonNode.DeepEquals(before, after))
        {
            changes.Add(new(path, ToElement(before), ToElement(after)));
        }
    }

    // An empty object or array says no more than no value does: the SDK writes one for a model's properties, and a manifest may leave it out.
    private static bool Blank(JsonNode? node) => node is null or JsonObject { Count: 0 } or JsonArray { Count: 0 };

    /// <summary>The paths of the values in an object, array elements left out, so a value that is in some array element counts once. Nulls are not values.</summary>
    internal static HashSet<string> Paths(JsonNode? node, string prefix = "")
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        Paths(prefix, node, paths);
        return paths;
    }

    private static void Paths(string path, JsonNode? node, HashSet<string> paths)
    {
        switch (node)
        {
            case null:
                break;
            case JsonObject { Count: > 0 } properties:
                foreach (var (key, value) in properties)
                {
                    Paths(path.Length == 0 ? key : $"{path}.{key}", value, paths);
                }

                break;
            case JsonArray { Count: > 0 } items:
                foreach (var item in items)
                {
                    Paths(path, item, paths);
                }

                break;
            case JsonValue when path.Length > 0:
                paths.Add(path);
                break;
        }
    }

    internal static JsonElement? ToElement(JsonNode? node)
    {
        if (node is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(node.ToJsonString());
        return document.RootElement.Clone();
    }

    // A property named by a resource ID, such as a user-assigned identity, is the same property however the ID is cased: Azure
    // returns IDs in its own casing. Such a key is the live object's key when it has one that differs only in case.
    private static string LiveKey(JsonObject live, string key) =>
        key.StartsWith('/') && !live.ContainsKey(key)
            ? live.Select(property => property.Key).FirstOrDefault(existing => string.Equals(existing, key, StringComparison.OrdinalIgnoreCase)) ?? key
            : key;

    private static bool IsNamed(JsonArray array) => array.Count > 0 && array.All(element => Name(element) is not null);

    private static string? Name(JsonNode? element) =>
        element is JsonObject properties && properties["name"] is JsonValue name && name.TryGetValue<string>(out var text) ? text : null;

    // Where the element with a name sits in an array, or -1. A name is never a position: "1" is the element called 1.
    private static int NamedPosition(JsonArray elements, string name)
    {
        for (var index = 0; index < elements.Count; index++)
        {
            if (string.Equals(Name(elements[index]), name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    // Where the element a pointer segment names sits in an array: the element with that name, else the element at that position, else -1.
    private static int Position(JsonArray elements, string segment) =>
        NamedPosition(elements, segment) is var named and >= 0
            ? named
            : int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var position) && position < elements.Count ? position : -1;
}
