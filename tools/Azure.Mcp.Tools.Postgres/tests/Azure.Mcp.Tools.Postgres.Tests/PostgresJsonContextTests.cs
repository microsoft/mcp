// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Postgres.Commands;
using Azure.Mcp.Tools.Postgres.Commands.Database;
using Azure.Mcp.Tools.Postgres.Commands.Server;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Postgres.Tests;

public sealed class PostgresJsonContextTests
{
    [Fact]
    public void ResultsAndSchemas_PreservePascalCaseNames()
    {
        AssertContract(new(["ColumnName: Value"]), PostgresJsonContext.Default.DatabaseQueryCommandResult,
            """{"QueryResult":["ColumnName: Value"]}""");
        AssertContract(new("max_connections: 100"), PostgresJsonContext.Default.ServerConfigGetCommandResult,
            """{"Configuration":"max_connections: 100"}""");
        AssertContract(new("100"), PostgresJsonContext.Default.ServerParamGetCommandResult,
            """{"ParameterValue":"100"}""");
        AssertContract(new("Updated", "max_connections", "200"), PostgresJsonContext.Default.ServerParamSetCommandResult,
            """{"Message":"Updated","Parameter":"max_connections","Value":"200"}""");
        AssertContract(new(["ColumnName: integer"]), PostgresJsonContext.Default.TableSchemaGetCommandResult,
            """{"Schema":["ColumnName: integer"]}""");
        AssertContract(new(["ServerName"], ["DatabaseName"], ["TableName"], true), PostgresJsonContext.Default.PostgresListCommandResult,
            """{"Servers":["ServerName"],"Databases":["DatabaseName"],"Tables":["TableName"],"ResultsTruncated":true}""");
    }

    [Theory]
    [InlineData("servers", null, """{"Servers":["ResourceName"]}""")]
    [InlineData("databases", null, """{"Databases":["ResourceName"]}""")]
    [InlineData("tables", null, """{"Tables":["ResourceName"]}""")]
    [InlineData("tables", false, """{"Tables":["ResourceName"],"ResultsTruncated":false}""")]
    [InlineData("tables", true, """{"Tables":["ResourceName"],"ResultsTruncated":true}""")]
    public void ListResults_OmitNullFieldsAndPreserveValues(string resource, bool? truncated, string expectedJson)
    {
        var result = new PostgresListCommand.PostgresListCommandResult(
            resource == "servers" ? ["ResourceName"] : null,
            resource == "databases" ? ["ResourceName"] : null,
            resource == "tables" ? ["ResourceName"] : null,
            truncated);

        Assert.Equal(expectedJson, SerializeResult(result, PostgresJsonContext.Default.PostgresListCommandResult));
    }

    [Fact]
    public void Results_PreserveEmptyValues()
    {
        Assert.Equal("""{"QueryResult":[]}""",
            SerializeResult(new DatabaseQueryCommand.DatabaseQueryCommandResult([]), PostgresJsonContext.Default.DatabaseQueryCommandResult));
        Assert.Equal("""{"ParameterValue":""}""",
            SerializeResult(new ServerParamGetCommand.ServerParamGetCommandResult(""), PostgresJsonContext.Default.ServerParamGetCommandResult));
        Assert.Equal("""{"Servers":[]}""",
            SerializeResult(new PostgresListCommand.PostgresListCommandResult([], null, null), PostgresJsonContext.Default.PostgresListCommandResult));
    }

    private static void AssertContract<T>(T result, JsonTypeInfo<T> typeInfo, string expectedJson)
    {
        Assert.Equal(expectedJson, SerializeResult(result, typeInfo));

        using var expected = JsonDocument.Parse(expectedJson);
        var schema = typeInfo.GetJsonSchemaAsNode();
        Assert.Equal(
            expected.RootElement.EnumerateObject().Select(static property => property.Name),
            schema["properties"]!.AsObject().Select(static property => property.Key));
    }

    private static string SerializeResult<T>(T result, JsonTypeInfo<T> typeInfo)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        ResponseResult.Create(result, typeInfo).Write(writer);
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
