// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Search.Commands;
using Azure.Mcp.Tools.Search.Commands.Index;
using Azure.Mcp.Tools.Search.Commands.Knowledge;
using Azure.Mcp.Tools.Search.Commands.Service;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Search.Tests;

public sealed class SearchJsonContextTests
{
    [Fact]
    public void IndexResult_PreservesPreviousNullAndFalseOutput()
    {
        var result = new IndexGetCommand.IndexGetCommandResult([
            new("summary", null, null),
            new("details", "", [new("id", "Edm.String", true, false, null, false, null, false)])
        ]);

        Assert.Equal(
            """{"indexes":[{"name":"summary","description":null,"fields":null},{"name":"details","description":"","fields":[{"name":"id","type":"Edm.String","key":true,"searchable":false,"filterable":null,"sortable":false,"facetable":null,"retrievable":false}]}]}""",
            WriteResponse(result, SearchJsonContext.Default.IndexGetCommandResult));
        Assert.Equal(
            """{"indexes":null}""",
            WriteResponse(new IndexGetCommand.IndexGetCommandResult(null!), SearchJsonContext.Default.IndexGetCommandResult));
    }

    [Fact]
    public void KnowledgeResults_PreservePreviousNullOutput()
    {
        var sources = new KnowledgeSourceGetCommand.KnowledgeSourceGetCommandResult([new("minimal", null, null)]);
        var bases = new KnowledgeBaseGetCommand.KnowledgeBaseGetCommandResult([new("kb", null!, [])]);
        var retrieval = new KnowledgeBaseRetrieveCommand.KnowledgeBaseRetrieveCommandResult(null!);

        Assert.Equal(
            """{"knowledgeSources":[{"name":"minimal","type":null,"description":null}]}""",
            WriteResponse(sources, SearchJsonContext.Default.KnowledgeSourceGetCommandResult));
        Assert.Equal(
            """{"knowledgeSources":null}""",
            WriteResponse(new KnowledgeSourceGetCommand.KnowledgeSourceGetCommandResult(null!), SearchJsonContext.Default.KnowledgeSourceGetCommandResult));
        Assert.Equal(
            """{"knowledgeBases":[{"name":"kb","description":null,"knowledgeSources":[]}]}""",
            WriteResponse(bases, SearchJsonContext.Default.KnowledgeBaseGetCommandResult));
        Assert.Equal(
            """{"knowledgeBases":[{"name":"kb","description":"","knowledgeSources":null}]}""",
            WriteResponse(new KnowledgeBaseGetCommand.KnowledgeBaseGetCommandResult([new("kb", "", null!)]), SearchJsonContext.Default.KnowledgeBaseGetCommandResult));
        Assert.Equal(
            """{"retrievalResult":null}""",
            WriteResponse(retrieval, SearchJsonContext.Default.KnowledgeBaseRetrieveCommandResult));
    }

    [Fact]
    public void IndexQueryResult_PreservesDocumentPropertyNamesNullsAndDefaultValues()
    {
        const string documentJson = """{"DocumentID":"1","@search.score":0,"IsActive":false,"OptionalValue":null}""";
        using var document = JsonDocument.Parse(documentJson);

        Assert.Equal(
            $$"""{"results":[{{documentJson}}]}""",
            WriteResponse(new IndexQueryCommand.IndexQueryCommandResult([document.RootElement]), SearchJsonContext.Default.IndexQueryCommandResult));
        Assert.Equal(
            """{"results":[]}""",
            WriteResponse(new IndexQueryCommand.IndexQueryCommandResult([]), SearchJsonContext.Default.IndexQueryCommandResult));
        Assert.Equal(
            """{"results":null}""",
            WriteResponse(new IndexQueryCommand.IndexQueryCommandResult(null!), SearchJsonContext.Default.IndexQueryCommandResult));
    }

    [Fact]
    public void ServiceListResult_PreservesPreviousOutput()
    {
        Assert.Equal(
            """{"services":["svc1","svc2"]}""",
            WriteResponse(new ServiceListCommand.ServiceListCommandResult(["svc1", "svc2"]), SearchJsonContext.Default.ServiceListCommandResult));
        Assert.Equal(
            """{"services":[]}""",
            WriteResponse(new ServiceListCommand.ServiceListCommandResult([]), SearchJsonContext.Default.ServiceListCommandResult));
        Assert.Equal(
            """{"services":null}""",
            WriteResponse(new ServiceListCommand.ServiceListCommandResult(null!), SearchJsonContext.Default.ServiceListCommandResult));
    }

    [Fact]
    public void KnowledgeBaseRetrieveResult_PreservesEmbeddedJson()
    {
        const string retrievalResult = """{"response":null,"references":[],"CustomName":false}""";
        var result = new KnowledgeBaseRetrieveCommand.KnowledgeBaseRetrieveCommandResult(retrievalResult);

        using var output = JsonDocument.Parse(WriteResponse(result, SearchJsonContext.Default.KnowledgeBaseRetrieveCommandResult));

        Assert.Equal(retrievalResult, output.RootElement.GetProperty("retrievalResult").GetString());
    }

    private static string WriteResponse<T>(T result, JsonTypeInfo<T> typeInfo)
    {
        var response = ResponseResult.Create(result, typeInfo);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Write(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseNamesAndRetainsNullableMetadata()
    {
        var schema = SearchJsonContext.Default.IndexGetCommandResult.GetJsonSchemaAsNode();
        var indexProperties = schema["properties"]!["indexes"]!["items"]!["properties"]!.AsObject();
        Assert.Equal(["name", "description", "fields"], indexProperties.Select(static property => property.Key));
        Assert.Equal(["string", "null"],
            indexProperties["description"]!["type"]!.AsArray().Select(static type => type!.GetValue<string>()));

        var fieldProperties = indexProperties["fields"]!["items"]!["properties"]!.AsObject();
        Assert.Equal(["name", "type", "key", "searchable", "filterable", "sortable", "facetable", "retrievable"],
            fieldProperties.Select(static property => property.Key));
        Assert.Equal(["boolean", "null"],
            fieldProperties["searchable"]!["type"]!.AsArray().Select(static type => type!.GetValue<string>()));

        var sourceSchema = SearchJsonContext.Default.KnowledgeSourceGetCommandResult.GetJsonSchemaAsNode();
        var sourceProperties = sourceSchema["properties"]!["knowledgeSources"]!["items"]!["properties"]!.AsObject();
        Assert.Equal(["name", "type", "description"], sourceProperties.Select(static property => property.Key));
    }
}
