// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelJsonTests
{
    private const string Entity = """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":70}],"labels":["a","b"]}}""";

    // Objects merge by property, null removes one, arrays of named objects merge by name, and a property named by a resource ID
    // is the live one however Azure cased the ID.
    [Theory]
    [InlineData("""{"a":1,"b":{"c":2,"d":3}}""", """{"b":{"c":9,"d":null},"e":4}""", """{"a":1,"b":{"c":9},"e":4}""")]
    [InlineData("""{"signals":[{"name":"cpu","t":1,"u":"x"},{"name":"mem"}]}""", """{"signals":[{"name":"cpu","t":9},{"name":"disk"}]}""", """{"signals":[{"name":"cpu","t":9,"u":"x"},{"name":"mem"},{"name":"disk"}]}""")]
    [InlineData("""{"labels":["a","b"]}""", """{"labels":["c"]}""", """{"labels":["c"]}""")]
    [InlineData("""{"ids":{"/subscriptions/s/resourcegroups/rg/providers/P/t/id1":{"clientId":"c"}}}""", """{"ids":{"/subscriptions/s/resourceGroups/RG/providers/P/t/id1":{}}}""", """{"ids":{"/subscriptions/s/resourcegroups/rg/providers/P/t/id1":{"clientId":"c"}}}""")]
    [InlineData("""{"tags":{"Env":"a"}}""", """{"tags":{"env":"b"}}""", """{"tags":{"Env":"a","env":"b"}}""")]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","t":2}]}""", """{"signals":[{"name":"001","t":9}]}""", """{"signals":[{"name":"a","t":1},{"name":"b","t":2},{"name":"001","t":9}]}""")]
    public void Merge_MergesAPartialObjectIntoALiveOne(string live, string patch, string expected)
    {
        var merged = HealthModelJson.Merge(JsonNode.Parse(live), JsonNode.Parse(patch)!);

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), merged), merged.ToJsonString());
    }

    // A pointer segment that meets an array is the name of an element, or its position. Removing what is not there changes nothing.
    [Theory]
    [InlineData("/properties/impact", "\"Limited\"", false, "properties.impact", """{"properties":{"impact":"Limited","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":70}],"labels":["a","b"]}}""")]
    [InlineData("/properties/signals/cpu/threshold", "90", false, "properties.signals.threshold", """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":90},{"name":"mem","threshold":70}],"labels":["a","b"]}}""")]
    [InlineData("/properties/signals/1/threshold", "90", false, "properties.signals.threshold", """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":90}],"labels":["a","b"]}}""")]
    [InlineData("/properties/signals/disk", """{"threshold":5}""", false, "properties.signals", """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":70},{"threshold":5,"name":"disk"}],"labels":["a","b"]}}""")]
    [InlineData("/properties/canvasPosition/x", "40", false, "properties.canvasPosition.x", """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":70}],"labels":["a","b"],"canvasPosition":{"x":40}}}""")]
    [InlineData("/properties/signals/cpu", null, true, "properties.signals", """{"properties":{"impact":"Standard","signals":[{"name":"mem","threshold":70}],"labels":["a","b"]}}""")]
    [InlineData("/properties/labels/0", null, true, "properties.labels", """{"properties":{"impact":"Standard","signals":[{"name":"cpu","threshold":80},{"name":"mem","threshold":70}],"labels":["b"]}}""")]
    [InlineData("/properties/signals/gone/threshold", null, true, "properties.signals", Entity)]
    [InlineData("/properties/nothing/here", null, true, "properties.nothing", Entity)]
    public void Edit_SetsOrRemovesTheValueAPointerNames(string pointer, string? value, bool remove, string path, string expected)
    {
        var root = JsonNode.Parse(Entity)!.AsObject();

        var problem = HealthModelJson.Edit(root, pointer, value is null ? null : JsonNode.Parse(value), remove, out var found);

        Assert.Null(problem);
        Assert.Equal(path, found);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), root), root.ToJsonString());
    }

    [Theory]
    [InlineData("/properties/signals/disk/threshold", "5", "finds no element 'disk'")]
    [InlineData("/properties/signals/disk", "5", "only an object can be added to an array")]
    [InlineData("/properties/impact/level", "5", "passes through a plain value")]
    [InlineData("", "5", "names the whole object")]
    public void Edit_SaysWhyAPointerCannotBeFollowed(string pointer, string value, string expected)
    {
        var root = JsonNode.Parse(Entity)!.AsObject();

        var problem = HealthModelJson.Edit(root, pointer, JsonNode.Parse(value), remove: false, out _);

        Assert.Contains(expected, problem, StringComparison.Ordinal);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Entity), root));
    }

    // Arrays of named objects compare by name, so the order of signals does not matter and one that is added or removed is one change.
    [Theory]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","t":2}]}""", """{"signals":[{"name":"b","t":2},{"name":"a","t":1}]}""", "")]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","t":2}]}""", """{"signals":[{"name":"a","t":9},{"name":"b","t":2}]}""", "signals[a].t")]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","t":2}]}""", """{"signals":[{"name":"a","t":1}]}""", "signals[b]")]
    [InlineData("""{"signals":[{"name":"a","t":1}]}""", """{"signals":[]}""", "signals[a]")]
    [InlineData("""{"signals":[{"name":"a","t":1}]}""", """{}""", "signals")]
    [InlineData("""{"labels":["a","b"],"empty":{},"none":[]}""", """{"labels":["a","c"]}""", "labels[1]")]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","t":2}]}""", """{"signals":[{"name":"a","t":1},{"name":"b","t":2},{"name":"1","t":9}]}""", "signals[1]")]
    [InlineData("""{"ids":{"/a/u1":{}}}""", """{"ids":{"/a/u2":{}}}""", "ids./a/u1,ids./a/u2")]
    [InlineData("""{"ids":{"/a/u1":{}}}""", """{"ids":{"/a/u1":{},"/a/u2":{}}}""", "ids./a/u2")]
    public void Diff_FindsTheValuesThatDiffer(string before, string after, string paths)
    {
        var changes = HealthModelJson.Diff(JsonNode.Parse(before), JsonNode.Parse(after));

        Assert.Equal(paths, string.Join(',', changes.Select(change => change.Path)));
    }
}
