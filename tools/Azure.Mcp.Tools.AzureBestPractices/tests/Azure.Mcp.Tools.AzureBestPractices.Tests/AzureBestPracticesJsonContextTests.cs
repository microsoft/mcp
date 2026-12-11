// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.AzureBestPractices.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.AzureBestPractices.Tests;

public class AzureBestPracticesJsonContextTests()
{
    [Theory]
    [InlineData(typeof(BestPracticesCommand.BestPracticesCommandResult), "{\"bestPractices\":null}", "{}")]
    [InlineData(typeof(AIAppBestPracticesCommand.AIAppBestPracticesCommandResult), "{\"bestPractices\":null}", "{}")]
    [InlineData(typeof(BestPracticesCommand.BestPracticesCommandResult), "{\"bestPractices\":[]}", "{\"bestPractices\":[]}")]
    [InlineData(typeof(AIAppBestPracticesCommand.AIAppBestPracticesCommandResult), "{\"bestPractices\":[]}", "{\"bestPractices\":[]}")]
    [InlineData(typeof(BestPracticesCommand.BestPracticesCommandResult), "{\"bestPractices\":[\"\",null,\"guidance\"]}", "{\"bestPractices\":[\"\",null,\"guidance\"]}")]
    [InlineData(typeof(AIAppBestPracticesCommand.AIAppBestPracticesCommandResult), "{\"bestPractices\":[\"\",null,\"guidance\"]}", "{\"bestPractices\":[\"\",null,\"guidance\"]}")]
    public void Serialize_OmitsNullPropertyAndPreservesArrays(Type resultType, string input, string expected)
    {
        var typeInfo = AzureBestPracticesJsonContext.Default.GetTypeInfo(resultType);
        Assert.NotNull(typeInfo);
        var result = JsonSerializer.Deserialize(input, typeInfo);
        Assert.NotNull(result);

        Assert.Equal(expected, JsonSerializer.Serialize(result, typeInfo));
        Assert.Equal(expected, JsonSerializer.Serialize(new ResponseResult(result, typeInfo)));
    }

    [Theory]
    [InlineData(typeof(BestPracticesCommand.BestPracticesCommandResult))]
    [InlineData(typeof(AIAppBestPracticesCommand.AIAppBestPracticesCommandResult))]
    public void Schema_UsesCamelCaseBestPracticesArray(Type resultType)
    {
        var typeInfo = AzureBestPracticesJsonContext.Default.GetTypeInfo(resultType);
        Assert.NotNull(typeInfo);
        var schema = JsonSerializer.SerializeToElement(typeInfo.GetJsonSchemaAsNode(
            new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true }));
        var property = Assert.Single(schema.GetProperty("properties").EnumerateObject());

        Assert.Equal("bestPractices", property.Name);
        Assert.Contains("array", property.Value.GetProperty("type").ToString());
        Assert.Equal("string", property.Value.GetProperty("items").GetProperty("type").GetString());
    }
}
