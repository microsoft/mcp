// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Azure.Mcp.Tools.Monitor.Services;

internal static class HealthModelJson
{
    /// <summary>
    /// Returns a copy of <paramref name="live"/> with <paramref name="patch"/> merged into it, by the rules of RFC 7396.
    /// Object properties merge. A null value removes its property. An array or a value replaces the live value.
    /// A patch object that contains only null values does not add an object where the live resource has none.
    /// When <paramref name="keepNull"/> is true, a null value stays in the result. The unknown-name check needs it.
    /// </summary>
    internal static JsonObject Merge(JsonElement? live, JsonElement patch, bool keepNull = false)
    {
        var merged = live is { ValueKind: JsonValueKind.Object } current
            ? JsonNode.Parse(current.GetRawText())!.AsObject()
            : new JsonObject();
        MergeInto(merged, patch, keepNull);
        return merged;
    }

    private static void MergeInto(JsonObject target, JsonElement patch, bool keepNull)
    {
        foreach (var property in patch.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Null && !keepNull)
            {
                target.Remove(property.Name);
            }
            else if (property.Value.ValueKind != JsonValueKind.Object)
            {
                target[property.Name] = JsonNode.Parse(property.Value.GetRawText());
            }
            else if (target[property.Name] is JsonObject child)
            {
                MergeInto(child, property.Value, keepNull);
            }
            else if (keepNull || HasValue(property.Value))
            {
                var added = new JsonObject();
                MergeInto(added, property.Value, keepNull);
                target[property.Name] = added;
            }
        }
    }

    // Returns false for an object that contains only null values, also in its child objects. An empty object has a value.
    private static bool HasValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => false,
        JsonValueKind.Object => !value.EnumerateObject().Any() || value.EnumerateObject().Any(property => HasValue(property.Value)),
        _ => true,
    };
}
