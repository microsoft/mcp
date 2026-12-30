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

public sealed class AdmeJsonContextTests()
{
    [Fact]
    public void CommandResults_PreservePreMigrationNullAndZeroValues()
    {
        AssertResultJson(
            new(new FetchRecordsResponse { Records = [], ConversionStatuses = [new ConversionStatus { Status = "success" }] }, null),
            AdmeJsonContext.Default.AdmeResponseFetchRecordsResponse,
            """{"result":{"records":[],"invalidRecords":null,"retryRecords":null,"notFound":null,"conversionStatuses":[{"id":null,"status":"success","errors":null}]},"correlationId":null}""");
        AssertResultJson(
            new(new HealthCheckResult(200), null),
            AdmeJsonContext.Default.AdmeResponseHealthCheckResult,
            """{"result":{"statusCode":200},"correlationId":null}""");
        AssertResultJson(
            new(new RecordListResult([]), null),
            AdmeJsonContext.Default.AdmeResponseRecordListResult,
            """{"result":{"results":[]},"correlationId":null}""");
        AssertResultJson(
            new(new RecordVersionsResponse { RecordId = "record-1", Versions = [0] }, null),
            AdmeJsonContext.Default.AdmeResponseRecordVersionsResponse,
            """{"result":{"recordId":"record-1","versions":[0]},"correlationId":null}""");
        AssertResultJson(
            new(new SchemaListResponse
            {
                SchemaInfos = [new SchemaInfo { SchemaIdentity = new SchemaIdentity { SchemaVersionMajor = 0 } }],
                Count = 0,
            }, null),
            AdmeJsonContext.Default.AdmeResponseSchemaListResponse,
            """{"result":{"schemaInfos":[{"schemaIdentity":{"id":null,"authority":null,"source":null,"entityType":null,"schemaVersionMajor":0,"schemaVersionMinor":null,"schemaVersionPatch":null},"status":null,"scope":null,"dateCreated":null,"createdBy":null,"supersededBy":null}],"offset":null,"count":0,"totalCount":null},"correlationId":null}""");
        AssertResultJson(
            new(new SearchResponse { Results = [], TotalCount = 0, Aggregations = [new SearchAggregation()] }, null),
            AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"result":{"results":[],"totalCount":0,"aggregations":[{"key":null,"count":0}],"phraseSuggestions":null},"correlationId":null}""");
        AssertResultJson(
            new(new StorageRecord { Version = 0, Acl = new(), Legal = new RecordLegal { LegalTags = [] }, Ancestry = new() }, null),
            AdmeJsonContext.Default.AdmeResponseStorageRecord,
            """{"result":{"id":null,"kind":null,"version":0,"acl":{"viewers":null,"owners":null},"legal":{"legaltags":[],"otherRelevantDataCountries":null,"status":null},"ancestry":{"parents":null},"tags":null,"createUser":null,"createTime":null,"modifyUser":null,"modifyTime":null,"data":null,"meta":null},"correlationId":null}""");
    }

    [Fact]
    public void CommandResults_PreserveEmbeddedJsonAndPopulatedEnvelopeProperties()
    {
        using var document = JsonDocument.Parse("""{"OriginalName":null,"Enabled":false,"Count":0}""");
        var embedded = document.RootElement;

        AssertResultJson(
            new(embedded, null),
            AdmeJsonContext.Default.AdmeResponseJsonElement,
            """{"result":{"OriginalName":null,"Enabled":false,"Count":0},"correlationId":null}""");
        AssertResultJson(
            new(new SearchResponse { Results = [embedded] }, "correlation-1") { NextCursor = "opaque-cursor" },
            AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"result":{"results":[{"OriginalName":null,"Enabled":false,"Count":0}],"totalCount":null,"aggregations":null,"phraseSuggestions":null},"correlationId":"correlation-1","nextCursor":"opaque-cursor"}""");
        AssertResultJson(
            new(new StorageRecord
            {
                Data = embedded,
                Meta = embedded,
                Extra = new() { ["CustomNull"] = embedded.GetProperty("OriginalName") },
            }, null),
            AdmeJsonContext.Default.AdmeResponseStorageRecord,
            """{"result":{"id":null,"kind":null,"version":null,"acl":null,"legal":null,"ancestry":null,"tags":null,"createUser":null,"createTime":null,"modifyUser":null,"modifyTime":null,"data":{"OriginalName":null,"Enabled":false,"Count":0},"meta":{"OriginalName":null,"Enabled":false,"Count":0},"CustomNull":null},"correlationId":null}""");
    }

    [Fact]
    public void CommandResults_OmitNullRequiredMembersAndPreserveEmptyEnvelopeValues()
    {
        var nullResult = JsonSerializer.Deserialize(
            """{"result":null,"correlationId":null}""",
            AdmeJsonContext.Default.AdmeResponseSearchResponse);
        Assert.NotNull(nullResult);
        AssertResultJson(nullResult, AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"correlationId":null}""");

        var nullResults = JsonSerializer.Deserialize("""{"results":null}""", AdmeJsonContext.Default.SearchResponse);
        Assert.NotNull(nullResults);
        AssertResultJson(new(nullResults, null), AdmeJsonContext.Default.AdmeResponseSearchResponse,
            """{"result":{"totalCount":null,"aggregations":null,"phraseSuggestions":null},"correlationId":null}""");

        var nullRecordIds = JsonSerializer.Deserialize("""{"results":null}""", AdmeJsonContext.Default.RecordListResult);
        Assert.NotNull(nullRecordIds);
        AssertResultJson(new(nullRecordIds, null), AdmeJsonContext.Default.AdmeResponseRecordListResult,
            """{"result":{},"correlationId":null}""");

        var nullSchemas = JsonSerializer.Deserialize("""{"schemaInfos":null}""", AdmeJsonContext.Default.SchemaListResponse);
        Assert.NotNull(nullSchemas);
        AssertResultJson(new(nullSchemas, null), AdmeJsonContext.Default.AdmeResponseSchemaListResponse,
            """{"result":{"offset":null,"count":null,"totalCount":null},"correlationId":null}""");

        var nullVersions = JsonSerializer.Deserialize(
            """{"recordId":null,"versions":null}""", AdmeJsonContext.Default.RecordVersionsResponse);
        Assert.NotNull(nullVersions);
        AssertResultJson(new(nullVersions, null), AdmeJsonContext.Default.AdmeResponseRecordVersionsResponse,
            """{"result":{},"correlationId":null}""");

        var nullRecords = JsonSerializer.Deserialize("""{"records":null}""", AdmeJsonContext.Default.FetchRecordsResponse);
        Assert.NotNull(nullRecords);
        AssertResultJson(new(nullRecords, null), AdmeJsonContext.Default.AdmeResponseFetchRecordsResponse,
            """{"result":{"invalidRecords":null,"retryRecords":null,"notFound":null,"conversionStatuses":null},"correlationId":null}""");

        AssertResultJson(
            new(new RecordListResult([]), "") { NextCursor = "" },
            AdmeJsonContext.Default.AdmeResponseRecordListResult,
            """{"result":{"results":[]},"correlationId":"","nextCursor":""}""");
    }

    [Fact]
    public void Context_PreservesPreMigrationServiceModelSerialization()
    {
        Assert.Equal(
            """{"kind":[],"query":"","limit":0,"queryAsOwner":false}""",
            JsonSerializer.Serialize(
                new SearchCursorRequest { Kind = [], Query = "", Limit = 0, QueryAsOwner = false },
                AdmeJsonContext.Default.SearchCursorRequest));
        Assert.Equal(
            """{"results":[],"cursor":null,"totalCount":null}""",
            JsonSerializer.Serialize(new SearchCursorResponse { Results = [] }, AdmeJsonContext.Default.SearchCursorResponse));
        Assert.Equal(
            """{"results":[],"aggregations":null,"phraseSuggestions":null,"totalCount":null}""",
            JsonSerializer.Serialize(new SearchQueryResponse { Results = [] }, AdmeJsonContext.Default.SearchQueryResponse));
        Assert.Equal(
            """{"cursor":null,"results":[]}""",
            JsonSerializer.Serialize(new QueryRecordsResponse { Results = [] }, AdmeJsonContext.Default.QueryRecordsResponse));
        Assert.Equal(
            """{"recordIds":null,"skippedRecordIds":null,"recordCount":null}""",
            JsonSerializer.Serialize(new UpsertRecordsResponse(), AdmeJsonContext.Default.UpsertRecordsResponse));
        Assert.Equal(
            """{"records":[]}""",
            JsonSerializer.Serialize(new FetchRecordsRequest { Records = [] }, AdmeJsonContext.Default.FetchRecordsRequest));
    }

    [Fact]
    public void Context_OmitsNullRequiredServiceProperties()
    {
        var query = JsonSerializer.Deserialize(
            """{"kind":null,"sort":{"field":null,"order":null}}""",
            AdmeJsonContext.Default.SearchQueryRequest);
        Assert.NotNull(query);
        Assert.Equal(
            """{"sort":{}}""",
            JsonSerializer.Serialize(query, AdmeJsonContext.Default.SearchQueryRequest));

        var fetch = JsonSerializer.Deserialize("""{"records":null}""", AdmeJsonContext.Default.FetchRecordsRequest);
        Assert.NotNull(fetch);
        Assert.Equal("{}", JsonSerializer.Serialize(fetch, AdmeJsonContext.Default.FetchRecordsRequest));

        var cursorRequest = JsonSerializer.Deserialize("""{"kind":null}""", AdmeJsonContext.Default.SearchCursorRequest);
        Assert.NotNull(cursorRequest);
        Assert.Equal("{}", JsonSerializer.Serialize(cursorRequest, AdmeJsonContext.Default.SearchCursorRequest));

        var cursorResponse = JsonSerializer.Deserialize("""{"results":null}""", AdmeJsonContext.Default.SearchCursorResponse);
        Assert.NotNull(cursorResponse);
        Assert.Equal("""{"cursor":null,"totalCount":null}""",
            JsonSerializer.Serialize(cursorResponse, AdmeJsonContext.Default.SearchCursorResponse));

        var queryResponse = JsonSerializer.Deserialize("""{"results":null}""", AdmeJsonContext.Default.SearchQueryResponse);
        Assert.NotNull(queryResponse);
        Assert.Equal("""{"aggregations":null,"phraseSuggestions":null,"totalCount":null}""",
            JsonSerializer.Serialize(queryResponse, AdmeJsonContext.Default.SearchQueryResponse));

        var records = JsonSerializer.Deserialize("""{"results":null}""", AdmeJsonContext.Default.QueryRecordsResponse);
        Assert.NotNull(records);
        Assert.Equal("""{"cursor":null}""",
            JsonSerializer.Serialize(records, AdmeJsonContext.Default.QueryRecordsResponse));
    }

    [Fact]
    public void Context_PreservesCaseInsensitiveDeserialization()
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
