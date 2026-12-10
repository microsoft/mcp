// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Fabric.Mcp.Tools.Core.Models;
using Xunit;

namespace Fabric.Mcp.Tools.Core.Tests.Models;

public sealed class CoreModelsSerializationTests()
{
    [Fact]
    public static void PublicContext_PreservesWireNamesWithCustomOptions()
    {
        var context = new CoreJsonContext(new JsonSerializerOptions { WriteIndented = true });
        var item = new FabricItem
        {
            Id = "item-id",
            DisplayName = "Notebook",
            Type = "Notebook",
            WorkspaceId = "workspace-id"
        };
        var itemJson = JsonSerializer.Serialize(item, context.FabricItem);

        using var itemDocument = JsonDocument.Parse(itemJson);
        Assert.Equal(
            ["id", "displayName", "description", "type", "workspaceId", "definition", "createdDate", "lastModifiedDate"],
            itemDocument.RootElement.EnumerateObject().Select(static property => property.Name));

        var deserializedItem = JsonSerializer.Deserialize(
            """{"id":"item-id","displayName":"Notebook","type":"Notebook","workspaceId":"workspace-id"}""",
            context.FabricItem);
        Assert.NotNull(deserializedItem);
        Assert.Equal(item.Id, deserializedItem.Id);
        Assert.Equal(item.DisplayName, deserializedItem.DisplayName);
        Assert.Equal(item.WorkspaceId, deserializedItem.WorkspaceId);

        var request = new CreateItemRequest { DisplayName = "Notebook", Type = "Notebook" };
        var requestJson = JsonSerializer.Serialize(request, context.CreateItemRequest);

        using var requestDocument = JsonDocument.Parse(requestJson);
        Assert.Equal(
            ["displayName", "type", "description", "definition", "folderId", "creationPayload", "options", "sensitivityLabelSettings"],
            requestDocument.RootElement.EnumerateObject().Select(static property => property.Name));

        var deserializedRequest = JsonSerializer.Deserialize(
            """{"displayName":"Notebook","type":"Notebook"}""",
            context.CreateItemRequest);
        Assert.NotNull(deserializedRequest);
        Assert.Equal(request.DisplayName, deserializedRequest.DisplayName);
        Assert.Equal(request.Type, deserializedRequest.Type);

        var searchRequest = new CatalogSearchRequest
        {
            Search = "notebook",
            Filter = "type eq 'Notebook'",
            PageSize = 10,
            ContinuationToken = "next"
        };
        var searchRequestJson = JsonSerializer.Serialize(searchRequest, context.CatalogSearchRequest);

        using var searchRequestDocument = JsonDocument.Parse(searchRequestJson);
        Assert.Equal(
            ["search", "filter", "pageSize", "continuationToken"],
            searchRequestDocument.RootElement.EnumerateObject().Select(static property => property.Name));

        var searchRequestResult = JsonSerializer.Deserialize(searchRequestJson, context.CatalogSearchRequest);
        Assert.NotNull(searchRequestResult);
        Assert.Equal(searchRequest.Search, searchRequestResult.Search);
        Assert.Equal(searchRequest.Filter, searchRequestResult.Filter);
        Assert.Equal(searchRequest.PageSize, searchRequestResult.PageSize);
        Assert.Equal(searchRequest.ContinuationToken, searchRequestResult.ContinuationToken);

        var searchResponse = new CatalogSearchResponse
        {
            Value =
            [
                new CatalogEntry
                {
                    Id = "entry-id",
                    Type = "Notebook",
                    CatalogEntryType = "Item",
                    DisplayName = "Notebook",
                    Description = "A notebook",
                    Hierarchy = new CatalogEntryHierarchy
                    {
                        Workspace = new CatalogWorkspace { Id = "workspace-id", DisplayName = "Workspace" }
                    }
                }
            ],
            ContinuationToken = "next"
        };
        var searchResponseJson = JsonSerializer.Serialize(searchResponse, context.CatalogSearchResponse);

        using var searchResponseDocument = JsonDocument.Parse(searchResponseJson);
        Assert.Equal(["value", "continuationToken"], searchResponseDocument.RootElement.EnumerateObject().Select(static property => property.Name));
        var entryElement = Assert.Single(searchResponseDocument.RootElement.GetProperty("value").EnumerateArray());
        Assert.Equal(
            ["id", "type", "catalogEntryType", "displayName", "description", "hierarchy"],
            entryElement.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(
            ["workspace"],
            entryElement.GetProperty("hierarchy").EnumerateObject().Select(static property => property.Name));
        Assert.Equal(
            ["id", "displayName"],
            entryElement.GetProperty("hierarchy").GetProperty("workspace").EnumerateObject().Select(static property => property.Name));

        var searchResponseResult = JsonSerializer.Deserialize(searchResponseJson, context.CatalogSearchResponse);
        Assert.NotNull(searchResponseResult);
        var entryResult = Assert.Single(searchResponseResult.Value);
        Assert.Equal("entry-id", entryResult.Id);
        Assert.Equal("Item", entryResult.CatalogEntryType);
        Assert.Equal("workspace-id", entryResult.Hierarchy?.Workspace?.Id);
    }
}
