// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.BicepSchema.Commands;
using Azure.Mcp.Tools.BicepSchema.Services.ResourceProperties.Entities;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.BicepSchema.Tests;

public class BicepSchemaJsonContextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("FunctionInput")]
    public void ResponseResult_UsesCamelCaseAndOmitsNulls_WhilePreservingExplicitNames(string? inputType)
    {
        var result = new BicepSchemaGetCommand.BicepSchemaGetCommandResult(
        [
            new ResourceFunctionTypeEntity
            {
                Name = "listKeys",
                ResourceType = "Microsoft.Storage/storageAccounts",
                ApiVersion = "2024-01-01",
                InputType = inputType,
                OutputType = "Keys"
            },
            new ObjectTypeEntity
            {
                Name = "Keys",
                Sensitive = false,
                Properties = [new("key", "string", null, null, null)]
            }
        ]);
        var responseResult = ResponseResult.Create(result, BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            responseResult.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var root = document.RootElement;
        Assert.Equal(["bicepSchemaResult"], root.EnumerateObject().Select(static property => property.Name));
        var entities = root.GetProperty("bicepSchemaResult");
        var function = entities[0];
        Assert.Equal("ResourceInstanceFunction", function.GetProperty("$type").GetString());
        Assert.Equal("Microsoft.Storage/storageAccounts", function.GetProperty("resourceType").GetString());
        Assert.Equal("2024-01-01", function.GetProperty("apiVersion").GetString());
        Assert.Equal("Keys", function.GetProperty("outputType").GetString());
        Assert.Equal("listKeys", function.GetProperty("name").GetString());
        if (inputType is null)
        {
            Assert.False(function.TryGetProperty("inputType", out _));
        }
        else
        {
            Assert.Equal(inputType, function.GetProperty("inputType").GetString());
        }

        var objectType = entities[1];
        Assert.Equal("Object", objectType.GetProperty("$type").GetString());
        Assert.False(objectType.GetProperty("sensitive").GetBoolean());
        Assert.False(objectType.TryGetProperty("additionalPropertiesType", out _));
        Assert.Equal(["name", "type"],
            objectType.GetProperty("properties")[0].EnumerateObject().Select(static property => property.Name));

        var roundTrip = JsonSerializer.Deserialize(root, BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult);
        Assert.NotNull(roundTrip);
        Assert.Equal(result.BicepSchemaResult, roundTrip.BicepSchemaResult);
    }

    [Fact]
    public void OutputSchema_UsesCamelCaseResultPropertyAndPreservesPolymorphism()
    {
        var schema = BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult.GetJsonSchemaAsNode();
        var properties = schema["properties"]!.AsObject();
        Assert.Equal(["bicepSchemaResult"], properties.Select(static property => property.Key));
        Assert.Equal("array", properties["bicepSchemaResult"]!["type"]!.GetValue<string>());

        var variants = properties["bicepSchemaResult"]!["items"]!["anyOf"]!.AsArray();
        Assert.Equal(4, variants.Count);
        var function = Assert.Single(variants, variant =>
            variant!["properties"]!["$type"]!["const"]!.GetValue<string>() == "ResourceInstanceFunction");
        var functionProperties = function!["properties"]!.AsObject();
        Assert.True(functionProperties.ContainsKey("resourceType"));
        Assert.True(functionProperties.ContainsKey("apiVersion"));
        Assert.True(functionProperties.ContainsKey("inputType"));
        Assert.True(functionProperties.ContainsKey("outputType"));
        Assert.DoesNotContain("inputType",
            function["required"]!.AsArray().Select(static property => property!.GetValue<string>()));
    }
}
