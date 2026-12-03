// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.ApplicationInsights.Commands;
using Azure.Mcp.Tools.ApplicationInsights.Commands.Recommendation;
using Xunit;

namespace Azure.Mcp.Tools.ApplicationInsights.Tests;

public sealed class ApplicationInsightsJsonContextTests
{
    [Fact]
    public void Serialize_ResultWithMissingRecommendations_PreservesNullProperty()
    {
        var typeInfo = ApplicationInsightsJsonContext.Default.RecommendationListCommandResult;
        var result = JsonSerializer.Deserialize("{}", typeInfo);
        Assert.NotNull(result);
        Assert.Null(result.Recommendations);

        Assert.Equal("""{"recommendations":null}""", JsonSerializer.Serialize(result, typeInfo));
    }

    [Fact]
    public void Serialize_Result_PreservesProviderJsonAndEmptyCollections()
    {
        var recommendation = new JsonObject
        {
            ["ProviderField"] = "value",
            ["optional"] = null,
            ["enabled"] = false,
            ["count"] = 0,
            ["items"] = new JsonArray()
        };
        var result = new RecommendationListCommand.RecommendationListCommandResult([recommendation]);

        var json = JsonSerializer.Serialize(result, ApplicationInsightsJsonContext.Default.RecommendationListCommandResult);

        Assert.Equal("""{"recommendations":[{"ProviderField":"value","optional":null,"enabled":false,"count":0,"items":[]}]}""", json);
        Assert.Equal(
            """{"recommendations":[]}""",
            JsonSerializer.Serialize(
                new RecommendationListCommand.RecommendationListCommandResult([]),
                ApplicationInsightsJsonContext.Default.RecommendationListCommandResult));
    }

    [Theory]
    [InlineData("""{"apps":null}""")]
    [InlineData("""{"apps":[]}""")]
    [InlineData("""{"apps":["33333333-3333-3333-3333-333333333333"]}""")]
    public void Serialize_ProfilerRequest_PreservesWireContract(string json)
    {
        var typeInfo = ApplicationInsightsJsonContext.Default.BulkAppsPostBody;
        var request = JsonSerializer.Deserialize(json, typeInfo);
        Assert.NotNull(request);

        Assert.Equal(json, JsonSerializer.Serialize(request, typeInfo));
    }

    [Fact]
    public void ExportSchema_Result_UsesCamelCaseUnconstrainedRecommendationsArray()
    {
        var schema = ApplicationInsightsJsonContext.Default.RecommendationListCommandResult.GetJsonSchemaAsNode();
        var properties = Assert.IsType<JsonObject>(schema["properties"]);
        var recommendations = Assert.IsType<JsonObject>(Assert.Single(properties).Value);

        Assert.True(properties.ContainsKey("recommendations"));
        Assert.Equal("array", recommendations["type"]?.GetValue<string>());
        Assert.False(recommendations.ContainsKey("items"));
    }
}
