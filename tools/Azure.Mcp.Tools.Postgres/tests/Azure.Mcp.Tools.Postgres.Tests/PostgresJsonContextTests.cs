// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Postgres.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Postgres.Tests;

public sealed class PostgresJsonContextTests
{
    [Fact]
    public void ResultsAndSchemas_UseCamelCase()
    {
        AssertContract(new(["ColumnName: Value"]), PostgresJsonContext.Default.DatabaseQueryCommandResult,
            """{"queryResult":["ColumnName: Value"]}""");
        AssertContract(new("max_connections: 100"), PostgresJsonContext.Default.ServerConfigGetCommandResult,
            """{"configuration":"max_connections: 100"}""");
        AssertContract(new("100"), PostgresJsonContext.Default.ServerParamGetCommandResult,
            """{"parameterValue":"100"}""");
        AssertContract(new("Updated", "max_connections", "200"), PostgresJsonContext.Default.ServerParamSetCommandResult,
            """{"message":"Updated","parameter":"max_connections","value":"200"}""");
        AssertContract(new(["ColumnName: integer"]), PostgresJsonContext.Default.TableSchemaGetCommandResult,
            """{"schema":["ColumnName: integer"]}""");
        AssertContract(new(["ServerName"], ["DatabaseName"], ["TableName"], true), PostgresJsonContext.Default.PostgresListCommandResult,
            """{"servers":["ServerName"],"databases":["DatabaseName"],"tables":["TableName"],"resultsTruncated":true}""");
    }

    [Theory]
    [InlineData("servers", null, """{"servers":["ResourceName"]}""")]
    [InlineData("databases", null, """{"databases":["ResourceName"]}""")]
    [InlineData("tables", null, """{"tables":["ResourceName"]}""")]
    [InlineData("tables", false, """{"tables":["ResourceName"],"resultsTruncated":false}""")]
    [InlineData("tables", true, """{"tables":["ResourceName"],"resultsTruncated":true}""")]
    public void ListResults_OmitNullFieldsAndPreserveValues(string resource, bool? truncated, string expectedJson)
    {
        var result = new PostgresListCommand.PostgresListCommandResult(
            resource == "servers" ? ["ResourceName"] : null,
            resource == "databases" ? ["ResourceName"] : null,
            resource == "tables" ? ["ResourceName"] : null,
            truncated);

        Assert.Equal(expectedJson, SerializeResult(result, PostgresJsonContext.Default.PostgresListCommandResult));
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
