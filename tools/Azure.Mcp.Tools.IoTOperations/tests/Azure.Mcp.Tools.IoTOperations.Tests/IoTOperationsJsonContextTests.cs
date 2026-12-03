// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.IoTOperations.Commands;
using Azure.Mcp.Tools.IoTOperations.Commands.Instance;
using Azure.Mcp.Tools.IoTOperations.Models;
using Azure.Mcp.Tools.IoTOperations.Services.Models;
using Xunit;

namespace Azure.Mcp.Tools.IoTOperations.Tests;

public class IoTOperationsJsonContextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListResult_OmitsFalseTruncationFlagAsBefore(bool areResultsTruncated)
    {
        var result = new InstanceListCommand.InstanceListCommandResult([], areResultsTruncated);

        var json = JsonSerializer.SerializeToElement(result, IoTOperationsJsonContext.Default.InstanceListCommandResult);

        string[] expected = areResultsTruncated ? ["instances", "areResultsTruncated"] : ["instances"];
        Assert.Equal(expected, json.EnumerateObject().Select(property => property.Name));
        Assert.Empty(json.GetProperty("instances").EnumerateArray());
        if (areResultsTruncated)
        {
            Assert.True(json.GetProperty("areResultsTruncated").GetBoolean());
        }
    }

    [Fact]
    public void GetResult_UsesCamelCaseAndOmitsOnlyNullInstanceFields()
    {
        var instance = new IoTOperationsInstanceInfo(
            "aio-01", null, "eastus2", "rg1", null, null, "1.4.62", "", null);
        var result = new InstanceGetCommand.InstanceGetCommandResult(instance);

        var json = JsonSerializer.SerializeToElement(result, IoTOperationsJsonContext.Default.InstanceGetCommandResult);

        Assert.Equal(["instance"], json.EnumerateObject().Select(property => property.Name));
        var value = json.GetProperty("instance");
        Assert.Equal(["name", "location", "resourceGroup", "version", "description"],
            value.EnumerateObject().Select(property => property.Name));
        Assert.Equal("", value.GetProperty("description").GetString());
        Assert.Equal("rg1", value.GetProperty("resourceGroup").GetString());
    }

    [Fact]
    public void ResultSchemas_UseCamelCaseProperties()
    {
        var listSchema = IoTOperationsJsonContext.Default.InstanceListCommandResult.GetJsonSchemaAsNode();
        var getSchema = IoTOperationsJsonContext.Default.InstanceGetCommandResult.GetJsonSchemaAsNode();

        Assert.NotNull(listSchema["properties"]?["instances"]);
        Assert.Equal("boolean", listSchema["properties"]?["areResultsTruncated"]?["type"]?.GetValue<string>());
        Assert.NotNull(getSchema["properties"]?["instance"]?["properties"]?["schemaRegistryResourceId"]);
        Assert.Null(listSchema["properties"]?["AreResultsTruncated"]);
        Assert.Null(getSchema["properties"]?["Instance"]);
    }

    [Theory]
    [InlineData("""{"description":null,"schemaRegistryRef":null}""", null, null)]
    [InlineData("""{"description":"","schemaRegistryRef":{"resourceId":"/schema/registry"}}""", "", "/schema/registry")]
    public void ResourceGraphParsing_PreservesCamelCaseAndNullValues(
        string properties, string? description, string? schemaRegistryResourceId)
    {
        using var document = JsonDocument.Parse(
            """{"name":"aio-01","resourceGroup":"rg1","properties":""" + properties + "}");

        var data = IoTOperationsInstanceData.FromJson(document.RootElement);

        Assert.NotNull(data);
        Assert.Equal("aio-01", data.Name);
        Assert.Equal("rg1", data.ResourceGroup);
        Assert.Null(data.Id);
        Assert.NotNull(data.Properties);
        Assert.Equal(description, data.Properties.Description);
        Assert.Equal(schemaRegistryResourceId, data.Properties.SchemaRegistryRef?.ResourceId);
    }
}
