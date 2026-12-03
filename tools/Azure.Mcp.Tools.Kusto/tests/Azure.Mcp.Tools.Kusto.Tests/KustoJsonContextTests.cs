// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Kusto.Commands;
using Azure.Mcp.Tools.Kusto.Models;
using Azure.Mcp.Tools.Kusto.Services;
using Azure.Mcp.Tools.Kusto.Services.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Kusto.Tests;

public sealed class KustoJsonContextTests()
{
    [Fact]
    public void Commands_DoNotAdvertiseStructuredResultMetadata()
    {
        var service = Substitute.For<IKustoService>();
        var resolver = Substitute.For<ISubscriptionResolver>();
        IBaseCommand[] commands =
        [
            new ClusterGetCommand(NullLogger<ClusterGetCommand>.Instance, service, resolver),
            new ClusterListCommand(NullLogger<ClusterListCommand>.Instance, service, resolver),
            new DatabaseListCommand(NullLogger<DatabaseListCommand>.Instance, service, resolver),
            new QueryCommand(NullLogger<QueryCommand>.Instance, service, resolver),
            new SampleCommand(NullLogger<SampleCommand>.Instance, service, resolver),
            new TableListCommand(NullLogger<TableListCommand>.Instance, service, resolver),
            new TableSchemaCommand(NullLogger<TableSchemaCommand>.Instance, service, resolver),
        ];

        Assert.All(commands, static command => Assert.Null(command.ResultTypeInfo));
    }

    [Fact]
    public void ClusterGetResult_PreservesNullPropertiesFalseAndEmptyStrings()
    {
        var cluster = new KustoClusterModel(
            ClusterName: "clusterA",
            Location: null,
            ResourceGroupName: "rg1",
            SubscriptionId: "sub123",
            Sku: null,
            Zones: "",
            Identity: null,
            ETag: "etag123",
            State: null,
            ProvisioningState: null,
            ClusterUri: null,
            DataIngestionUri: null,
            StateReason: null,
            IsStreamingIngestEnabled: false,
            EngineType: null,
            IsAutoStopEnabled: null);
        var result = ResponseResult.Create(
            new ClusterGetCommand.ClusterGetCommandResult(cluster),
            KustoJsonContext.Default.ClusterGetCommandResult);

        var output = JsonSerializer.SerializeToElement(result).GetProperty("cluster");

        Assert.Equal(
            ["name", "location", "resourceGroup", "subscription", "sku", "zones", "identity", "etag",
                "state", "provisioningState", "clusterUri", "dataIngestionUri", "stateReason",
                "isStreamingIngestEnabled", "engineType", "isAutoStopEnabled"],
            output.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("clusterA", output.GetProperty("name").GetString());
        Assert.Equal("rg1", output.GetProperty("resourceGroup").GetString());
        Assert.Equal("sub123", output.GetProperty("subscription").GetString());
        Assert.Equal("", output.GetProperty("zones").GetString());
        Assert.False(output.GetProperty("isStreamingIngestEnabled").GetBoolean());
        foreach (var name in new[] { "location", "sku", "identity", "state", "provisioningState",
            "clusterUri", "dataIngestionUri", "stateReason", "engineType", "isAutoStopEnabled" })
        {
            Assert.Equal(JsonValueKind.Null, output.GetProperty(name).ValueKind);
        }
    }

    [Fact]
    public void ResultWrappers_PreserveNullProperties()
    {
        AssertNullProperty("""{"cluster":null}""", "cluster", KustoJsonContext.Default.ClusterGetCommandResult);
        AssertNullProperty("""{"clusters":null,"areResultsTruncated":false}""", "clusters", KustoJsonContext.Default.ClusterListCommandResult);
        AssertNullProperty("""{"databases":null}""", "databases", KustoJsonContext.Default.DatabaseListCommandResult);
        AssertNullProperty("""{"tables":null}""", "tables", KustoJsonContext.Default.TableListCommandResult);
        AssertNullProperty("""{"schema":null}""", "schema", KustoJsonContext.Default.TableSchemaCommandResult);
        AssertNullProperty("""{"items":null}""", "items", KustoJsonContext.Default.QueryCommandResult);
        AssertNullProperty("""{"results":null}""", "results", KustoJsonContext.Default.SampleCommandResult);
    }

    private static void AssertNullProperty<T>(string json, string propertyName, JsonTypeInfo<T> typeInfo)
    {
        var result = JsonSerializer.Deserialize(json, typeInfo);
        Assert.NotNull(result);
        var output = JsonSerializer.SerializeToElement(result, typeInfo);
        Assert.Equal(JsonValueKind.Null, output.GetProperty(propertyName).ValueKind);
    }

    [Fact]
    public void ClusterListResult_PreservesFalseAndEmptyCollections()
    {
        var output = JsonSerializer.SerializeToElement(
            new ClusterListCommand.ClusterListCommandResult([], false),
            KustoJsonContext.Default.ClusterListCommandResult);

        Assert.Empty(output.GetProperty("clusters").EnumerateArray());
        Assert.False(output.GetProperty("areResultsTruncated").GetBoolean());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueryAndSampleResults_PreserveRowPropertyNamesNullsAndDefaultValues(bool sample)
    {
        using var document = JsonDocument.Parse("""{"ColumnName":null,"Count":0,"Enabled":false}""");
        var rows = new List<JsonElement> { document.RootElement };

        var output = sample
            ? JsonSerializer.SerializeToElement(new SampleCommand.SampleCommandResult(rows), KustoJsonContext.Default.SampleCommandResult)
            : JsonSerializer.SerializeToElement(new QueryCommand.QueryCommandResult(rows), KustoJsonContext.Default.QueryCommandResult);

        var row = Assert.Single(output.GetProperty(sample ? "results" : "items").EnumerateArray());
        Assert.Equal(["ColumnName", "Count", "Enabled"], row.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(JsonValueKind.Null, row.GetProperty("ColumnName").ValueKind);
        Assert.Equal(0, row.GetProperty("Count").GetInt32());
        Assert.False(row.GetProperty("Enabled").GetBoolean());
    }

    [Fact]
    public void ClusterGetSchema_PreservesCamelCaseAndExplicitPropertyNames()
    {
        var schema = KustoJsonContext.Default.ClusterGetCommandResult.GetJsonSchemaAsNode();
        var properties = schema["properties"]!["cluster"]!["properties"]!.AsObject();

        Assert.Equal(
            ["name", "location", "resourceGroup", "subscription", "sku", "zones", "identity", "etag",
                "state", "provisioningState", "clusterUri", "dataIngestionUri", "stateReason",
                "isStreamingIngestEnabled", "engineType", "isAutoStopEnabled"],
            properties.Select(static property => property.Key));
        Assert.Equal(
            ["boolean", "null"],
            properties["isAutoStopEnabled"]!["type"]!.AsArray().Select(static type => type!.GetValue<string>()));
    }

    [Fact]
    public void ClusterData_StillDeserializesBackendPropertyNamesNullsAndFalse()
    {
        using var document = JsonDocument.Parse("""
            {
                "id": "/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.Kusto/clusters/clusterA",
                "name": "clusterA",
                "location": null,
                "properties": {
                    "uri": "https://clusterA.kusto.windows.net",
                    "stateReason": null,
                    "enableAutoStop": false
                }
            }
            """);

        var cluster = KustoClusterData.FromJson(document.RootElement);

        Assert.NotNull(cluster);
        Assert.Equal("clusterA", cluster.ResourceName);
        Assert.Null(cluster.Location);
        Assert.NotNull(cluster.Properties);
        Assert.Equal(new Uri("https://clusterA.kusto.windows.net"), cluster.Properties.ClusterUri);
        Assert.Null(cluster.Properties.StateReason);
        Assert.False(cluster.Properties.IsAutoStopEnabled);
    }
}
