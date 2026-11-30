// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelJsonTests
{
    // Objects merge by property, null removes one, every array is replaced as a whole (a signal is removed by sending the
    // signals without it), and a property named by a resource ID is the live one however Azure cased the ID.
    [Theory]
    [InlineData("""{"a":1,"b":{"c":2,"d":3}}""", """{"b":{"c":9,"d":null},"e":4}""", """{"a":1,"b":{"c":9},"e":4}""")]
    [InlineData("""{"signals":[{"name":"cpu","t":1,"u":"x"},{"name":"mem"}]}""", """{"signals":[{"name":"cpu","t":9},{"name":"disk"}]}""", """{"signals":[{"name":"cpu","t":9},{"name":"disk"}]}""")]
    [InlineData("""{"signals":[{"name":"cpu"},{"name":"mem"}]}""", """{"signals":[{"name":"mem"}]}""", """{"signals":[{"name":"mem"}]}""")]
    [InlineData("""{"signals":[{"name":"cpu"}]}""", """{"signals":[]}""", """{"signals":[]}""")]
    [InlineData("""{"labels":["a","b"]}""", """{"labels":["c"]}""", """{"labels":["c"]}""")]
    [InlineData("""{"ids":{"/subscriptions/s/resourcegroups/rg/providers/P/t/id1":{"clientId":"c"}}}""", """{"ids":{"/subscriptions/s/resourceGroups/RG/providers/P/t/id1":{}}}""", """{"ids":{"/subscriptions/s/resourcegroups/rg/providers/P/t/id1":{"clientId":"c"}}}""")]
    [InlineData("""{"tags":{"Env":"a"}}""", """{"tags":{"env":"b"}}""", """{"tags":{"Env":"a","env":"b"}}""")]
    [InlineData("""{"a":1}""", """{"b":{"c":null,"d":1}}""", """{"a":1,"b":{"d":1}}""")]
    public void Merge_MergesAPartialObjectIntoALiveOne(string live, string desired, string expected)
    {
        var merged = HealthModelJson.Merge(JsonNode.Parse(live)!.AsObject(), JsonNode.Parse(desired)!.AsObject());

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), merged), merged.ToJsonString());
    }

    // The paths of the values in a resource, with array elements left out, so what an element holds counts once. Nulls and empty containers are no values.
    [Theory]
    [InlineData("""{"a":1,"b":{"c":"x","d":null,"e":{}},"f":[]}""", "a,b.c")]
    [InlineData("""{"signals":[{"name":"a","t":1},{"name":"b","u":[{"v":true}]}]}""", "signals.name,signals.t,signals.u.v")]
    [InlineData("""{"ids":{"/a/u1":{},"/a/u2":{"clientId":"c"}}}""", "ids./a/u2.clientId")]
    public void Paths_ListsTheValuesOfAResource(string json, string expected)
    {
        var paths = HealthModelJson.Paths(JsonNode.Parse(json));

        Assert.Equal(expected, string.Join(',', paths.Order(StringComparer.Ordinal)));
    }

    [Fact]
    public void Paths_OfNothing_IsEmpty()
    {
        Assert.Empty(HealthModelJson.Paths(null));
    }

    // A manifest may nest as deep as the parser allows, and neither a merge nor a listing of its paths needs a frame for each level.
    [Fact]
    public void MergeAndPaths_ReadAnObjectAsDeepAsAManifestMayBe()
    {
        var json = string.Concat(Enumerable.Repeat("{\"a\":", 62)) + "1" + new string('}', 62);
        var live = JsonNode.Parse(json)!.AsObject();
        var desired = JsonNode.Parse(json)!.AsObject();

        var merged = HealthModelJson.Merge(live, desired);

        Assert.Equal(json, merged.ToJsonString());
        Assert.Equal(string.Join('.', Enumerable.Repeat("a", 62)), Assert.Single(HealthModelJson.Paths(merged)));
    }
}
