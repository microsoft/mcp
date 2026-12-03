// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Fabric.Mcp.Tools.Docs.Commands;
using Fabric.Mcp.Tools.Docs.Commands.BestPractices;
using Fabric.Mcp.Tools.Docs.Commands.PublicApis;
using Fabric.Mcp.Tools.Docs.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Fabric.Mcp.Tools.Docs.Tests.Commands;

public sealed class FabricJsonContextTests()
{
    public static TheoryData<Type, string> ResultContracts => new()
    {
        { typeof(GetExamplesCommand.ExampleFileResult), "Examples" },
        { typeof(GetBestPracticesCommand.GetBestPracticesCommandResult), "bestPractices" },
        { typeof(GetItemApisCommand.GetItemApisCommandResult), "publicApi" },
        { typeof(GetItemDefinitionCommand.GetItemDefinitionCommandResult), "definition" },
        { typeof(GetPlatformApisCommand.GetPlatformApisCommandResult), "publicApi" },
        { typeof(ListItemTypesCommand.ItemTypeListCommandResult), "ItemTypes" }
    };

    [Fact]
    public void ItemTypes_ResponseResultPreservesPropertyNameAndEmptyCollections()
    {
        var result = ResponseResult.Create(
            new ListItemTypesCommand.ItemTypeListCommandResult([]),
            FabricJsonContext.Default.ItemTypeListCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Write(writer);
        }

        using var payload = JsonDocument.Parse(stream.ToArray());
        var property = Assert.Single(payload.RootElement.EnumerateObject());
        Assert.Equal("ItemTypes", property.Name);
        Assert.Equal(JsonValueKind.Array, property.Value.ValueKind);
        Assert.Empty(property.Value.EnumerateArray());
    }

    [Fact]
    public void Examples_PreservesPropertyNameFileNamesAndContents()
    {
        const string example = """{"enabled":false,"count":0,"optional":null}""";
        var result = new GetExamplesCommand.ExampleFileResult(
            new Dictionary<string, string> { ["CreateNotebook.json"] = example });

        var payload = JsonSerializer.SerializeToElement(result, FabricJsonContext.Default.ExampleFileResult);

        var property = Assert.Single(payload.EnumerateObject());
        Assert.Equal("Examples", property.Name);
        var file = Assert.Single(property.Value.EnumerateObject());
        Assert.Equal("CreateNotebook.json", file.Name);
        Assert.Equal(example, file.Value.GetString());
    }

    [Fact]
    public void PublicApi_PreservesNamesNestedKeysAndNullFields()
    {
        var result = new GetItemApisCommand.GetItemApisCommandResult(
            new FabricPublicApi(null!, new Dictionary<string, string> { ["NotebookModel"] = "definition" }));

        var payload = JsonSerializer.SerializeToElement(result, FabricJsonContext.Default.GetItemApisCommandResult);

        var property = Assert.Single(payload.EnumerateObject());
        Assert.Equal("publicApi", property.Name);
        Assert.Equal(["apiSpecification", "apiModelDefinitions"],
            property.Value.EnumerateObject().Select(static field => field.Name));
        Assert.Equal(JsonValueKind.Null, property.Value.GetProperty("apiSpecification").ValueKind);
        Assert.Equal("definition", property.Value.GetProperty("apiModelDefinitions").GetProperty("NotebookModel").GetString());
    }

    [Theory]
    [MemberData(nameof(ResultContracts))]
    public void ResultSchema_UsesTheSerializedPropertyName(Type resultType, string propertyName)
    {
        var typeInfo = FabricJsonContext.Default.GetTypeInfo(resultType);
        Assert.NotNull(typeInfo);
        var schema = typeInfo.GetJsonSchemaAsNode();

        var property = Assert.Single(schema["properties"]!.AsObject());
        Assert.Equal(propertyName, property.Key);
    }

    [Theory]
    [MemberData(nameof(ResultContracts))]
    public void ResultSerialization_WritesNullProperties(Type resultType, string propertyName)
    {
        var typeInfo = FabricJsonContext.Default.GetTypeInfo(resultType);
        Assert.NotNull(typeInfo);
        var result = JsonSerializer.Deserialize($$"""{"{{propertyName}}":null}""", typeInfo);
        Assert.NotNull(result);

        var payload = JsonSerializer.SerializeToElement(result, typeInfo);

        var property = Assert.Single(payload.EnumerateObject());
        Assert.Equal(propertyName, property.Name);
        Assert.Equal(JsonValueKind.Null, property.Value.ValueKind);
    }
}
