// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildManifestTests
{
    [Fact]
    public void Parse_ReadsObjectsPatchesAndDeletes()
    {
        var manifest = HealthModelBuildManifest.Parse(
            """
            {
              "healthModel": { "location": "swedencentral" },
              "entities": [ { "name": "api", "properties": { "displayName": "API" } }, ],
              "patches": [ { "kind": "entities", "names": ["api", "web"], "set": { "/properties/impact": "Limited" }, "remove": ["/properties/icon"] } ],
              "delete": { "relationships": ["old"], "healthModel": false }
            }
            """,
            "shop");

        Assert.Equal([(HealthModelKind.HealthModel, "shop"), (HealthModelKind.Entities, "api")], manifest.Objects.Select(item => (item.Kind, item.Name)));
        var patch = Assert.Single(manifest.Patches);
        Assert.Equal((HealthModelKind.Entities, "api,web", "/properties/impact", "/properties/icon"), (patch.Kind, string.Join(',', patch.Names), patch.Set.Single().Pointer, patch.Remove.Single()));
        Assert.Equal([(HealthModelKind.Relationships, "old")], manifest.Deletes);
    }

    // Every mistake is named, so one retry can fix them all.
    [Theory]
    [InlineData("{", "is not JSON")]
    [InlineData("[]", "must be a JSON object")]
    [InlineData("""{"nope":1}""", "'nope' is not a manifest section")]
    [InlineData("""{"3":[]}""", "'3' is not a manifest section")]
    [InlineData("""{"delete":{"3":["api"]}}""", "delete.3 must be an array of names")]
    [InlineData("""{"entities":{}}""", "entities must be an array")]
    [InlineData("""{"entities":[{"name":""}]}""", "entities[0] must be an object with a name")]
    [InlineData("""{"entities":[{"properties":{}}]}""", "entities[0] must be an object with a name")]
    [InlineData("""{"entities":[{"name":"api"},{"name":"API"}]}""", "entities/API is in the manifest twice")]
    [InlineData("""{"patches":[{"kind":"entities","set":{"/a":1}}]}""", "patches[0] must be")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"]}]}""", "patches[0] must be")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"],"set":{"properties.a":1}}]}""", "patches[0] must be")]
    [InlineData("""{"patches":[{"kind":"healthModel","names":["api"],"set":{"/a":1}}]}""", "patches[0] must be")]
    [InlineData("""{"patches":[{"kind":"entities","names":["a*"],"where":{},"set":{"/a":1}}]}""", "patches[0] must be")]
    [InlineData("""{"delete":{"entities":"a"}}""", "delete.entities must be an array of names")]
    [InlineData("""{"entities":[{"name":"api"}],"delete":{"entities":["API"]}}""", "entities/api is both written and deleted")]
    [InlineData("""{"entities":[{"name":"api"}],"delete":{"healthModel":true}}""", "cannot go with anything else")]
    [InlineData("""{"entities":[],"entities":[{"name":"x"}]}""", "Duplicate property 'entities'")]
    [InlineData("""{"entities":[{"name":"x","name":"y"}]}""", "Duplicate property 'name'")]
    [InlineData("""{"authenticationSettings,signalDefinitions":[{"name":"web"}]}""", "'authenticationSettings,signalDefinitions' is not a manifest section")]
    [InlineData("""{"delete":{"authenticationSettings,signalDefinitions":["web"]}}""", "delete.authenticationSettings,signalDefinitions must be an array of names")]
    [InlineData("""{"patches":[{"kind":"authenticationSettings,signalDefinitions","names":["web"],"set":{"/a":1}}]}""", "patches[0] must be")]
    public void Parse_NamesWhatIsWrong(string json, string expected)
    {
        var failure = Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(json, "shop"));

        Assert.StartsWith("Invalid --manifest:", failure.Message);
        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    // Which names the API accepts is for the API to say: the manifest takes any name that is there.
    [Theory]
    [InlineData("c1")]
    [InlineData("my_api")]
    [InlineData("a/b")]
    public void Parse_LeavesNamesToTheApi(string name)
    {
        var manifest = HealthModelBuildManifest.Parse(new System.Text.Json.Nodes.JsonObject
        {
            ["entities"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject { ["name"] = name }),
            ["delete"] = new System.Text.Json.Nodes.JsonObject { ["relationships"] = new System.Text.Json.Nodes.JsonArray(name) },
        }.ToJsonString(), "shop");

        Assert.Equal(name, Assert.Single(manifest.Objects).Name);
        Assert.Equal(name, Assert.Single(manifest.Deletes).Name);
    }

    [Fact]
    public void Parse_RefusesAManifestThatIsTooLarge()
    {
        var tooLong = "{\"entities\":[]}" + new string(' ', HealthModelBuildManifest.MaxLength);
        var tooMany = "{\"delete\":{\"entities\":[" + string.Join(',', Enumerable.Range(0, HealthModelBuildManifest.MaxObjects + 1).Select(index => $"\"ent{index}\"")) + "]}}";

        Assert.Contains("the limit is 1000000", Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(tooLong, "shop")).Message, StringComparison.Ordinal);
        Assert.Contains("the limit is 1000", Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(tooMany, "shop")).Message, StringComparison.Ordinal);
    }

    // A patch is applied to each name with each pointer, so names times pointers is bounded too, not only the names.
    [Fact]
    public void Parse_RefusesPatchesThatMakeTooManyEdits()
    {
        var names = new JsonArray([.. Enumerable.Range(0, HealthModelBuildManifest.MaxObjects).Select(index => (JsonNode)$"ent{index}")]);
        var set = new JsonObject();
        foreach (var index in Enumerable.Range(0, 11))
        {
            set[$"/properties/p{index}"] = 1;
        }

        var json = new JsonObject { ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = names, ["set"] = set }) }.ToJsonString();

        Assert.Contains("the limit is 10000", Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(json, "shop")).Message, StringComparison.Ordinal);
    }

    // The same object named twice is edited once.
    [Fact]
    public void Parse_ReadsTheNamesOfAPatchOnce()
    {
        var manifest = HealthModelBuildManifest.Parse("""{"patches":[{"kind":"entities","names":["api","API","web","api"],"set":{"/properties/impact":"Limited"}}]}""", "shop");

        Assert.Equal(["api", "web"], Assert.Single(manifest.Patches).Names);
    }

    // A pointer is followed one object per segment, so it is as deep as a manifest may be and no deeper.
    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    [InlineData(10_000, true)]
    public void Parse_RefusesAPointerOfTooManySegments(int segments, bool refused)
    {
        var json = new JsonObject
        {
            ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray("api"), ["set"] = new JsonObject { [string.Concat(Enumerable.Repeat("/a", segments))] = 1 } }),
        }.ToJsonString();

        var parse = () => HealthModelBuildManifest.Parse(json, "shop");

        Assert.Equal(refused, Record.Exception(parse)?.Message.Contains("more than 64 segments", StringComparison.Ordinal) ?? false);
    }
}
