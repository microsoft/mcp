// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Insights.Commands;
using Xunit;

namespace Azure.Mcp.Tools.Insights.Tests;

public class InsightsJsonContextTests
{
    [Fact]
    public void Options_UseCamelCaseAndOmitNulls()
    {
        var options = InsightsJsonContext.Default.Options;

        Assert.Equal(JsonIgnoreCondition.WhenWritingNull, options.DefaultIgnoreCondition);
        Assert.Same(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
    }

    [Fact]
    public void Serialize_PopulatedResult_WritesAllCamelCaseProperties()
    {
        var result = new InsightsGetCommand.InsightsGetCommandResult(
            [new InsightsGetCommand.InsightEntry("insight-001", "TLS1_2 dominates", "Pin TLS1_2.")]);

        var json = JsonSerializer.SerializeToNode(result, InsightsJsonContext.Default.InsightsGetCommandResult)!.AsObject();

        var insights = Assert.IsType<JsonArray>(Assert.Single(json, p => p.Key == "insights").Value);
        var entry = Assert.IsType<JsonObject>(Assert.Single(insights));
        Assert.Equal(["id", "pattern", "implication"], entry.Select(p => p.Key));
        Assert.Equal("insight-001", entry["id"]!.GetValue<string>());
        Assert.Equal("TLS1_2 dominates", entry["pattern"]!.GetValue<string>());
        Assert.Equal("Pin TLS1_2.", entry["implication"]!.GetValue<string>());
    }

    [Fact]
    public void Serialize_NullProperties_AreStillWritten()
    {
        var nullInsights = JsonSerializer.Serialize(
            new InsightsGetCommand.InsightsGetCommandResult(null!),
            InsightsJsonContext.Default.InsightsGetCommandResult);
        var nullEntryFields = JsonSerializer.Serialize(
            new InsightsGetCommand.InsightsGetCommandResult([new InsightsGetCommand.InsightEntry(null!, null!, null!)]),
            InsightsJsonContext.Default.InsightsGetCommandResult);

        Assert.Equal("""{"insights":null}""", nullInsights);
        Assert.Equal("""{"insights":[{"id":null,"pattern":null,"implication":null}]}""", nullEntryFields);
    }

    [Fact]
    public void Serialize_EmptyResult_KeepsEmptyInsightsArray()
    {
        var result = new InsightsGetCommand.InsightsGetCommandResult([]);

        var json = JsonSerializer.Serialize(result, InsightsJsonContext.Default.InsightsGetCommandResult);

        Assert.Equal("""{"insights":[]}""", json);
    }
}
