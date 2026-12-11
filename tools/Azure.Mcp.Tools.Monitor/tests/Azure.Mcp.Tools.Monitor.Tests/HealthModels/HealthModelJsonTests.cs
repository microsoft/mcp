// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelJsonTests
{
    [Theory]
    [InlineData("""{"a":1,"b":{"c":2,"d":3}}""", """{"b":{"c":9,"d":null},"e":4}""", """{"a":1,"b":{"c":9},"e":4}""")]
    [InlineData("""{"signals":[{"name":"cpu","t":1,"u":"x"},{"name":"mem"}]}""", """{"signals":[{"name":"cpu","t":9},{"name":"disk"}]}""", """{"signals":[{"name":"cpu","t":9},{"name":"disk"}]}""")]
    [InlineData("""{"signals":[{"name":"cpu"},{"name":"mem"}]}""", """{"signals":[{"name":"mem"}]}""", """{"signals":[{"name":"mem"}]}""")]
    [InlineData("""{"signals":[{"name":"cpu"}]}""", """{"signals":[]}""", """{"signals":[]}""")]
    [InlineData("""{"labels":["a","b"]}""", """{"labels":["c"]}""", """{"labels":["c"]}""")]
    [InlineData("""{"tags":{"Env":"a"}}""", """{"tags":{"env":"b"}}""", """{"tags":{"Env":"a","env":"b"}}""")]
    [InlineData("""{"a":1}""", """{"b":{"c":null,"d":1}}""", """{"a":1,"b":{"d":1}}""")]
    [InlineData("""{"a":1}""", """{"b":{"c":null,"d":{"e":null}}}""", """{"a":1}""")]
    [InlineData("""{"a":1}""", """{"b":{}}""", """{"a":1,"b":{}}""")]
    [InlineData("""{"b":"x"}""", """{"b":{"c":1}}""", """{"b":{"c":1}}""")]
    [InlineData("""{"a":1,"b":{"c":2}}""", """{"b":{"c":null},"d":null}""", """{"a":1,"b":{"c":null},"d":null}""", true)]
    public void Merge_MergesAPartialObjectIntoALiveOne(string live, string desired, string expected, bool keepNull = false)
    {
        using var liveDoc = JsonDocument.Parse(live);
        using var desiredDoc = JsonDocument.Parse(desired);
        using var expectedDoc = JsonDocument.Parse(expected);
        var merged = HealthModelJson.Merge(liveDoc.RootElement, desiredDoc.RootElement, keepNull);
        using var mergedDoc = JsonDocument.Parse(merged.ToJsonString());
        Assert.True(JsonElement.DeepEquals(expectedDoc.RootElement, mergedDoc.RootElement), mergedDoc.RootElement.GetRawText());
    }

    // Exercise the parser depth limit.
    [Fact]
    public void Merge_ReadsAnObjectAsDeepAsAManifestMayBe()
    {
        var json = string.Concat(Enumerable.Repeat("{\"a\":", 62)) + "1" + new string('}', 62);
        using var liveDoc = JsonDocument.Parse(json);
        using var desiredDoc = JsonDocument.Parse(json);

        var merged = HealthModelJson.Merge(liveDoc.RootElement, desiredDoc.RootElement);

        using var mergedDoc = JsonDocument.Parse(merged.ToJsonString());
        Assert.True(JsonElement.DeepEquals(liveDoc.RootElement, mergedDoc.RootElement), mergedDoc.RootElement.GetRawText());
    }
}
