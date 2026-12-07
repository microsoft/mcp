// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.MySql.Commands;
using Xunit;

namespace Azure.Mcp.Tools.MySql.Tests;

public sealed class MySqlJsonContextTests
{
    [Fact]
    public void CommandResults_PreservePascalCasePropertyNames()
    {
        AssertContract(new(["row"]), MySqlJsonContext.Default.DatabaseQueryCommandResult,
            """{"Results":["row"]}""");
        AssertContract(new(["server"], ["database"], ["table"], false), MySqlJsonContext.Default.MySqlListCommandResult,
            """{"Servers":["server"],"Databases":["database"],"Tables":["table"],"TablesTruncated":false}""");
        AssertContract(new("{}"), MySqlJsonContext.Default.ServerConfigGetCommandResult,
            """{"Configuration":"{}"}""");
        AssertContract(new("timeout", "20"), MySqlJsonContext.Default.ServerParamGetCommandResult,
            """{"Parameter":"timeout","Value":"20"}""");
        AssertContract(new("timeout", "30"), MySqlJsonContext.Default.ServerParamSetCommandResult,
            """{"Parameter":"timeout","Value":"30"}""");
        AssertContract(new(["id int"]), MySqlJsonContext.Default.TableSchemaGetCommandResult,
            """{"Schema":["id int"]}""");
    }

    [Fact]
    public void ListResult_OmitsNullPropertiesButPreservesFalse()
    {
        var servers = JsonSerializer.Serialize(new(["server"], null, null), MySqlJsonContext.Default.MySqlListCommandResult);
        var tables = JsonSerializer.Serialize(new(null, null, [], false), MySqlJsonContext.Default.MySqlListCommandResult);

        Assert.Equal("""{"Servers":["server"]}""", servers);
        Assert.Equal("""{"Tables":[],"TablesTruncated":false}""", tables);
    }

    [Fact]
    public void ServerConfiguration_PreservesPascalCaseIncludingAcronyms()
    {
        AssertContract(new()
        {
            ServerName = "server",
            Location = "eastus",
            Version = "8.0",
            SKU = "Standard_B1ms",
            StorageSizeGB = 20,
            BackupRetentionDays = 7,
            GeoRedundantBackup = "Disabled"
        }, MySqlJsonContext.Default.ServerConfigGetResult,
            """{"ServerName":"server","Location":"eastus","Version":"8.0","SKU":"Standard_B1ms","StorageSizeGB":20,"BackupRetentionDays":7,"GeoRedundantBackup":"Disabled"}""");
    }

    [Fact]
    public void ServerConfiguration_OmitsNullsAndRemainsAJsonStringInCommandResult()
    {
        var configuration = JsonSerializer.Serialize(new()
        {
            ServerName = "server",
            StorageSizeGB = 0
        }, MySqlJsonContext.Default.ServerConfigGetResult);
        var output = JsonSerializer.SerializeToElement(new(configuration), MySqlJsonContext.Default.ServerConfigGetCommandResult);

        Assert.Equal("""{"ServerName":"server","StorageSizeGB":0}""", configuration);
        Assert.Equal(JsonValueKind.String, output.GetProperty("Configuration").ValueKind);
        Assert.Equal(configuration, output.GetProperty("Configuration").GetString());
    }

    private static void AssertContract<T>(T result, JsonTypeInfo<T> typeInfo, string expectedJson)
    {
        var output = JsonSerializer.Serialize(result, typeInfo);
        Assert.Equal(expectedJson, output);

        using var expected = JsonDocument.Parse(expectedJson);
        var schemaProperties = typeInfo.GetJsonSchemaAsNode()["properties"]!.AsObject();
        Assert.Equal(expected.RootElement.EnumerateObject().Select(static property => property.Name),
            schemaProperties.Select(static property => property.Key));
    }
}
