// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Reads JSON into an Azure SDK model and uses the serialization of the model as the schema. Thus no property list is necessary.
/// The SDK serialization has two formats:
/// <list type="bullet">
/// <item>The JSON format "J" keeps each unknown name as an additional property and writes it again. It also writes read-only properties.</item>
/// <item>The wire format "W" ignores each unknown name. A write with "W" gives the request body. It contains a null or a default value for each required property that is absent.</item>
/// </list>
/// A path uses dots for properties and brackets for array indexes, for example <c>properties.signals[0].name</c>.
/// </summary>
internal static class SdkModelSchema
{
    internal static readonly ModelReaderWriterOptions Wire = new("W");

    /// <summary>
    /// Reads <paramref name="json"/> into a model of <paramref name="type"/>. <c>Missing</c> contains each path that the
    /// request body must contain but that <paramref name="json"/> does not give a value.
    /// </summary>
    internal static (object Model, List<string> Missing) Read(Type type, BinaryData json, ModelReaderWriterContext context)
    {
        var model = ModelReaderWriter.Read(json, type, Wire, context)!;
        using var given = JsonDocument.Parse(json);
        var paths = Paths(given.RootElement, withNull: false);
        var probe = model;

        // The SDK omits a complex property when it is absent. Build an empty properties object to expose its required children.
        if (!given.RootElement.TryGetProperty("properties", out var properties) || properties.ValueKind == JsonValueKind.Null)
        {
            var input = JsonNode.Parse(json.ToString())!.AsObject();
            input["properties"] = new JsonObject();
            probe = ModelReaderWriter.Read(BinaryData.FromString(input.ToJsonString()), type, Wire, context)!;
            paths.Add("properties");
        }

        using var body = Write(probe, Wire, context);
        return (model, Absent(body.RootElement, paths));
    }

    /// <summary>
    /// Returns each path of <paramref name="json"/> that a model of <paramref name="type"/> does not have.
    /// The method also examines a name with a null value. Thus it finds a misspelled name in a removal.
    /// </summary>
    internal static List<string> UnknownPaths(Type type, BinaryData json, ModelReaderWriterContext context)
    {
        using var all = Write(ModelReaderWriter.Read(json, type, ModelReaderWriterOptions.Json, context)!, ModelReaderWriterOptions.Json, context);
        using var known = Write(ModelReaderWriter.Read(json, type, Wire, context)!, ModelReaderWriterOptions.Json, context);
        return Absent(all.RootElement, Paths(known.RootElement, withNull: true));
    }

    internal static JsonDocument Write(object model, ModelReaderWriterOptions options, ModelReaderWriterContext context) =>
        JsonDocument.Parse(ModelReaderWriter.Write(model, options, context));

    /// <summary>Returns true when the SDK cannot read a value because it has the wrong JSON type or format.</summary>
    internal static bool IsReadError(Exception ex) =>
        ex is InvalidOperationException or FormatException or JsonException or ArgumentException or InvalidCastException or KeyNotFoundException;

    // Returns the highest paths of source that are not in paths. The method does not examine the children of such a path.
    private static List<string> Absent(JsonElement source, HashSet<string> paths)
    {
        var absent = new List<string>();
        var pending = new Stack<(string Path, JsonElement Value)>([(string.Empty, source)]);
        while (pending.TryPop(out var node))
        {
            if (!paths.Contains(node.Path))
            {
                absent.Add(node.Path);
                continue;
            }

            foreach (var child in Children(node.Path, node.Value))
            {
                pending.Push(child);
            }
        }

        absent.Sort(StringComparer.Ordinal);
        return absent;
    }

    private static HashSet<string> Paths(JsonElement root, bool withNull)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<(string Path, JsonElement Value)>([(string.Empty, root)]);
        while (pending.TryPop(out var node))
        {
            if (withNull || node.Value.ValueKind != JsonValueKind.Null)
            {
                paths.Add(node.Path);
                foreach (var child in Children(node.Path, node.Value))
                {
                    pending.Push(child);
                }
            }
        }

        return paths;
    }

    private static IEnumerable<(string Path, JsonElement Value)> Children(string path, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => value.EnumerateObject().Select(property => (path.Length == 0 ? property.Name : $"{path}.{property.Name}", property.Value)),
        JsonValueKind.Array => value.EnumerateArray().Select((item, index) => ($"{path}[{index}]", item)),
        _ => [],
    };
}
