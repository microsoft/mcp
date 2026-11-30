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
    public void Parse_ReadsWritesAndDeletes()
    {
        var manifest = HealthModelBuildManifest.Parse(
            """
            {
              "healthModel": { "location": "swedencentral" },
              "entities": [ { "name": "api", "properties": { "displayName": "API" } }, ],
              "delete": { "relationships": ["old"], "signalDefinitions": [] }
            }
            """,
            "shop");

        Assert.Equal([(HealthModelKind.HealthModel, "shop"), (HealthModelKind.Entities, "api")], manifest.Writes.Select(item => (item.Kind, item.Name)));
        Assert.Equal([(HealthModelKind.Relationships, "old")], manifest.Deletes);
    }

    // Every mistake is named, so one retry can fix them all.
    [Theory]
    [InlineData("{", "is not JSON")]
    [InlineData("[]", "must be a JSON object")]
    [InlineData("""{"nope":1}""", "'nope' is not a manifest section")]
    [InlineData("""{"3":[]}""", "'3' is not a manifest section")]
    [InlineData("""{"patches":[]}""", "'patches' is not a manifest section")]
    [InlineData("""{"healthModel":[]}""", "healthModel must be an object")]
    [InlineData("""{"entities":{}}""", "entities must be an array")]
    [InlineData("""{"entities":[{"name":""}]}""", "entities[0] must be an object with a name")]
    [InlineData("""{"entities":[{"properties":{}}]}""", "entities[0] must be an object with a name")]
    [InlineData("""{"entities":[{"name":"api"},{"name":"API"}]}""", "entities/API is in the manifest twice")]
    [InlineData("""{"delete":{"entities":["api","API"]}}""", "entities/API is in the manifest twice")]
    [InlineData("""{"delete":[]}""", "delete must be an object")]
    [InlineData("""{"delete":{"3":["api"]}}""", "delete.3 is not a kind of resource that can be deleted")]
    [InlineData("""{"delete":{"healthModel":true}}""", "delete.healthModel is not a kind of resource that can be deleted")]
    [InlineData("""{"delete":{"entities":"a"}}""", "delete.entities must be an array of names")]
    [InlineData("""{"entities":[{"name":"api"}],"delete":{"entities":["API"]}}""", "entities/api is both written and deleted")]
    [InlineData("""{"entities":[],"entities":[{"name":"x"}]}""", "Duplicate property 'entities'")]
    [InlineData("""{"entities":[{"name":"x","name":"y"}]}""", "Duplicate property 'name'")]
    [InlineData("""{"authenticationSettings,signalDefinitions":[{"name":"web"}]}""", "'authenticationSettings,signalDefinitions' is not a manifest section")]
    [InlineData("""{"delete":{"authenticationSettings,signalDefinitions":["web"]}}""", "delete.authenticationSettings,signalDefinitions is not a kind of resource that can be deleted")]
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
        var manifest = HealthModelBuildManifest.Parse(new JsonObject
        {
            ["entities"] = new JsonArray(new JsonObject { ["name"] = name }),
            ["delete"] = new JsonObject { ["relationships"] = new JsonArray(name) },
        }.ToJsonString(), "shop");

        Assert.Equal(name, Assert.Single(manifest.Writes).Name);
        Assert.Equal(name, Assert.Single(manifest.Deletes).Name);
    }

    [Fact]
    public void Parse_RefusesAManifestThatIsTooLarge()
    {
        var tooLong = "{\"entities\":[]}" + new string(' ', HealthModelBuildManifest.MaxLength);

        Assert.Contains("the limit is 1000000", Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(tooLong, "shop")).Message, StringComparison.Ordinal);
    }

    // The limit counts every named resource, written or deleted; the model itself is not one.
    [Theory]
    [InlineData(1_000, 0, false)]
    [InlineData(1_001, 0, true)]
    [InlineData(500, 501, true)]
    [InlineData(0, 1_001, true)]
    public void Parse_RefusesAManifestThatNamesTooManyResources(int written, int deleted, bool refused)
    {
        var json = new JsonObject
        {
            ["healthModel"] = new JsonObject { ["location"] = "swedencentral" },
            ["entities"] = new JsonArray([.. Enumerable.Range(0, written).Select(index => (JsonNode)new JsonObject { ["name"] = $"w{index}" })]),
            ["delete"] = new JsonObject { ["relationships"] = new JsonArray([.. Enumerable.Range(0, deleted).Select(index => (JsonNode)$"d{index}")]) },
        }.ToJsonString();

        var parse = () => HealthModelBuildManifest.Parse(json, "shop");

        Assert.Equal(refused, Record.Exception(parse)?.Message.Contains("the limit is 1000", StringComparison.Ordinal) ?? false);
    }

    // Mistakes beyond the eighth are counted, not listed.
    [Fact]
    public void Parse_NamesAtMostEightMistakes()
    {
        var json = new JsonObject { ["entities"] = new JsonArray([.. Enumerable.Range(0, 10).Select(_ => (JsonNode)new JsonObject())]) }.ToJsonString();

        var message = Assert.Throws<ArgumentException>(() => HealthModelBuildManifest.Parse(json, "shop")).Message;

        Assert.Equal(8, message.Split("must be an object with a name").Length - 1);
        Assert.EndsWith("(2 more)", message, StringComparison.Ordinal);
    }
}
