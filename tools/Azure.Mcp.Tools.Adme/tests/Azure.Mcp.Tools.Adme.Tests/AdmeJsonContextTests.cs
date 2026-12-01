// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Adme.Models;
using Azure.Mcp.Tools.Adme.Models.Schema;
using Azure.Mcp.Tools.Adme.Models.Search;
using Azure.Mcp.Tools.Adme.Models.Storage;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Adme.Tests;

public sealed class AdmeJsonContextTests
{
    [Fact]
    public void CommandResults_OmitNullModelPropertiesAndRetainZeroValues()
    {
        AssertResultJson(
            new(new FetchRecordsResponse { Records = [], ConversionStatuses = [new ConversionStatus { Status = "success" }] }, null),
            AdmeJsonContext.Default.AdmeResponseFetchRecordsResponse,
            """{"result":{"records":[],"conversionStatuses":[{"status":"success"}]}}""");
        AssertResultJson(
            new(new HealthCheckResult(200), null),
            AdmeJsonContext.Default.AdmeResponseHealthCheckResult,
            """{"result":{"statusCode":200}}""");
        AssertResultJson(
            new(new RecordListResult([]), null),
            AdmeJsonContext.Default.AdmeResponseRecordListResult,
            """{"result":{"results":[]}}""");
        AssertResultJson(
            new(new RecordVersionsResponse { RecordId = "record-1", Versions = [0] }, null),
            AdmeJsonContext.Default.AdmeResponseRecordVersionsResponse,
            """{"result":{"recordId":"record-1","versions":[0]}}""");
        AssertResultJson(
            new(new SchemaListResponse
            {
                SchemaInfos = [new SchemaInfo { SchemaIdentity = new SchemaIdentity { SchemaVersionMajor = 0 } }],
                Count = 0,
            }, null),
            AdmeJsonContext.Default.AdmeResponseSchemaListResponse,
            """{"result":{"schemaInfos":[{"schemaIdentity":{"schemaVersionMajor":0}}],"count":0}}""");
        AssertResultJson(
            new(new SearchResponse { Results = [], TotalCount = 0, Aggregations = [new SearchAggregation()] }, null),
            AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"result":{"results":[],"totalCount":0,"aggregations":[{"count":0}]}}""");
        AssertResultJson(
            new(new StorageRecord { Version = 0, Legal = new RecordLegal { LegalTags = [] } }, null),
            AdmeJsonContext.Default.AdmeResponseStorageRecord,
            """{"result":{"version":0,"legal":{"legaltags":[]}}}""");
    }

    [Fact]
    public void CommandResults_PreserveEmbeddedJsonAndPopulatedEnvelopeProperties()
    {
        using var document = JsonDocument.Parse("""{"OriginalName":null,"Enabled":false,"Count":0}""");
        var embedded = document.RootElement;

        AssertResultJson(
            new(embedded, null),
            AdmeJsonContext.Default.AdmeResponseJsonElement,
            """{"result":{"OriginalName":null,"Enabled":false,"Count":0}}""");
        AssertResultJson(
            new(new SearchResponse { Results = [embedded] }, "correlation-1") { NextCursor = "opaque-cursor" },
            AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"result":{"results":[{"OriginalName":null,"Enabled":false,"Count":0}]},"correlationId":"correlation-1","nextCursor":"opaque-cursor"}""");
        AssertResultJson(
            new(new StorageRecord
            {
                Data = embedded,
                Meta = embedded,
                Extra = new() { ["CustomNull"] = embedded.GetProperty("OriginalName") },
            }, null),
            AdmeJsonContext.Default.AdmeResponseStorageRecord,
            """{"result":{"data":{"OriginalName":null,"Enabled":false,"Count":0},"meta":{"OriginalName":null,"Enabled":false,"Count":0},"CustomNull":null}}""");
    }

    [Fact]
    public void Contexts_PreserveCaseInsensitiveDeserialization()
    {
        var result = JsonSerializer.Deserialize(
            """{"result":{"totalCount":0,"results":[]},"correlationId":"correlation-1"}""".ToUpperInvariant(),
            AdmeJsonContext.Default.AdmeResponseSearchResponse);
        Assert.NotNull(result);
        Assert.Equal(0, result.Result.TotalCount);
        Assert.Empty(result.Result.Results);
        Assert.Equal("CORRELATION-1", result.CorrelationId);

        var sort = AdmeServiceHelper.ParseSort("""{"FIELD":["id"],"ORDER":["ASC"]}""");
        Assert.NotNull(sort);
        Assert.Equal(["id"], sort.Field);
        Assert.Equal(["ASC"], sort.Order);
    }

    [Fact]
    public void ResultSchemas_UseSerializedPropertyNamesAndRetainOptionalMetadata()
    {
        var search = JsonSchemaExporter.GetJsonSchemaAsNode(AdmeJsonContext.Default.AdmeResponseSearchResponse);
        var envelope = search["properties"]!;
        Assert.NotNull(envelope["correlationId"]);
        Assert.NotNull(envelope["nextCursor"]);
        Assert.Null(envelope["CorrelationId"]);
        var result = envelope["result"]!["properties"]!;
        Assert.NotNull(result["totalCount"]);
        Assert.NotNull(result["aggregations"]);
        Assert.Null(result["TotalCount"]);

        var schemas = JsonSchemaExporter.GetJsonSchemaAsNode(AdmeJsonContext.Default.AdmeResponseSchemaListResponse);
        var schemaResult = schemas["properties"]!["result"]!["properties"]!;
        Assert.NotNull(schemaResult["schemaInfos"]);
        Assert.NotNull(schemaResult["totalCount"]);

        var storage = JsonSchemaExporter.GetJsonSchemaAsNode(AdmeJsonContext.Default.AdmeResponseStorageRecord);
        var legal = storage["properties"]!["result"]!["properties"]!["legal"]!["properties"]!;
        Assert.NotNull(legal["legaltags"]);
        Assert.Null(legal["legalTags"]);
    }

    private static void AssertResultJson<T>(AdmeResponse<T> result, JsonTypeInfo<AdmeResponse<T>> typeInfo, string expected)
    {
        var response = new CommandResponse { Results = ResponseResult.Create(result, typeInfo) };
        var payload = JsonSerializer.SerializeToElement(response, ModelsJsonContext.Default.CommandResponse).GetProperty("results");
        Assert.Equal(expected, payload.GetRawText());
    }
}
