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
    public void CommandResults_SerializeAndExportSchemaWithCamelCaseProperties()
    {
        AssertContract(new(["row"]), MySqlJsonContext.Default.DatabaseQueryCommandResult,
            """{"results":["row"]}""");
        AssertContract(new(["server"], ["database"], ["table"], false), MySqlJsonContext.Default.MySqlListCommandResult,
            """{"servers":["server"],"databases":["database"],"tables":["table"],"tablesTruncated":false}""");
        AssertContract(new("{}"), MySqlJsonContext.Default.ServerConfigGetCommandResult,
            """{"configuration":"{}"}""");
        AssertContract(new("timeout", "20"), MySqlJsonContext.Default.ServerParamGetCommandResult,
            """{"parameter":"timeout","value":"20"}""");
        AssertContract(new("timeout", "30"), MySqlJsonContext.Default.ServerParamSetCommandResult,
            """{"parameter":"timeout","value":"30"}""");
        AssertContract(new(["id int"]), MySqlJsonContext.Default.TableSchemaGetCommandResult,
            """{"schema":["id int"]}""");
    }

    [Fact]
    public void ListResult_OmitsNullPropertiesButPreservesFalse()
    {
        var servers = JsonSerializer.Serialize(new(["server"], null, null), MySqlJsonContext.Default.MySqlListCommandResult);
        var tables = JsonSerializer.Serialize(new(null, null, [], false), MySqlJsonContext.Default.MySqlListCommandResult);

        Assert.Equal("""{"servers":["server"]}""", servers);
        Assert.Equal("""{"tables":[],"tablesTruncated":false}""", tables);
    }

    [Fact]
    public void ServerConfiguration_UsesCamelCaseIncludingAcronyms()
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
            """{"serverName":"server","location":"eastus","version":"8.0","sku":"Standard_B1ms","storageSizeGB":20,"backupRetentionDays":7,"geoRedundantBackup":"Disabled"}""");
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

        Assert.Equal("""{"serverName":"server","storageSizeGB":0}""", configuration);
        Assert.Equal(JsonValueKind.String, output.GetProperty("configuration").ValueKind);
        Assert.Equal(configuration, output.GetProperty("configuration").GetString());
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
