// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.Search.Commands;
using Azure.Mcp.Tools.Search.Commands.Index;
using Azure.Mcp.Tools.Search.Commands.Knowledge;
using Azure.Mcp.Tools.Search.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Search.Tests;

public sealed class SearchJsonContextTests
{
    [Fact]
    public void IndexResult_OmitsNullMetadataAndPreservesFalseFlags()
    {
        var result = new IndexGetCommand.IndexGetCommandResult([
            new("summary", null, null),
            new("details", "", [new("id", "Edm.String", true, false, null, false, null, false)])
        ]);
        var response = ResponseResult.Create(result, SearchJsonContext.Default.IndexGetCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var indexes = document.RootElement.GetProperty("indexes");
        Assert.Equal("""{"name":"summary"}""", indexes[0].GetRawText());
        Assert.Equal("", indexes[1].GetProperty("description").GetString());
        var field = indexes[1].GetProperty("fields")[0];
        Assert.Equal("id", field.GetProperty("name").GetString());
        Assert.Equal("Edm.String", field.GetProperty("type").GetString());
        Assert.True(field.GetProperty("key").GetBoolean());
        Assert.False(field.GetProperty("searchable").GetBoolean());
        Assert.False(field.GetProperty("sortable").GetBoolean());
        Assert.False(field.GetProperty("retrievable").GetBoolean());
        Assert.False(field.TryGetProperty("filterable", out _));
        Assert.False(field.TryGetProperty("facetable", out _));
    }

    [Fact]
    public void KnowledgeSourceResult_OmitsNullMetadataAndKeepsPresentValues()
    {
        var result = new KnowledgeSourceGetCommand.KnowledgeSourceGetCommandResult([
            new("minimal", null, null),
            new("complete", "searchIndex", "")
        ]);

        var output = JsonSerializer.SerializeToElement(result, SearchJsonContext.Default.KnowledgeSourceGetCommandResult);

        var sources = output.GetProperty("knowledgeSources");
        Assert.Equal("""{"name":"minimal"}""", sources[0].GetRawText());
        Assert.Equal("searchIndex", sources[1].GetProperty("type").GetString());
        Assert.Equal("", sources[1].GetProperty("description").GetString());
    }

    [Fact]
    public void IndexQueryResult_PreservesDocumentPropertyNamesNullsAndDefaultValues()
    {
        using var document = JsonDocument.Parse(
            """{"DocumentID":"1","@search.score":0,"IsActive":false,"OptionalValue":null}""");
        var result = new IndexQueryCommand.IndexQueryCommandResult([document.RootElement]);

        var output = JsonSerializer.SerializeToElement(result, SearchJsonContext.Default.IndexQueryCommandResult);

        Assert.Equal(document.RootElement.GetRawText(), output.GetProperty("results")[0].GetRawText());
    }

    [Fact]
    public void KnowledgeBaseRetrieveResult_PreservesEmbeddedJson()
    {
        const string retrievalResult = """{"response":null,"references":[],"CustomName":false}""";
        var result = new KnowledgeBaseRetrieveCommand.KnowledgeBaseRetrieveCommandResult(retrievalResult);

        var output = JsonSerializer.SerializeToElement(result, SearchJsonContext.Default.KnowledgeBaseRetrieveCommandResult);

        Assert.Equal(retrievalResult, output.GetProperty("retrievalResult").GetString());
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
