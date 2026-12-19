// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Adme.Models.Search;
using Azure.Mcp.Tools.Adme.Services;
using Azure.Mcp.Tools.Adme.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Adme.Tests.Services;

public sealed class SearchServiceTests
{
    [Fact]
    public async Task QueryAsync_PostsExactOsduPayloadAndDeserializesResponse()
    {
        var handler = JsonHandler(HttpStatusCode.OK,
            """{"results":[],"aggregations":[{"key":"kind","count":2}],"totalCount":2}""");
        var httpClientFactory = new FakeHttpClientFactory(handler);
        var service = CreateService(httpClientFactory);
        var spatialFilter = JsonDocument.Parse("""{"field":"data.Wgs84Coordinates"}""").RootElement.Clone();

        var response = await service.QueryAsync(
            TestConstants.Endpoint, TestConstants.DataPartition,
            new SearchQueryRequest
            {
                Kind = ["*:*:*:*"],
                Query = "data.FieldID:Volve*",
                SuggestPhrase = "well",
                Limit = 5,
                Offset = 20,
                ReturnedFields = ["id"],
                AggregateBy = "kind",
                TrackTotalCount = true,
                Sort = new SearchSort
                {
                    Field = ["data.Name.keyword"],
                    Order = ["DESC"],
                    Filter = ["data.Nested.Id:1"],
                },
                SpatialFilter = spatialFilter,
                QueryAsOwner = true,
                ExcludedFields = ["data.Big"],
                HighlightedFields = ["data.FieldID"],
            },
            TestConstants.Tenant, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, response.Result.TotalCount);
        Assert.Equal(2, Assert.Single(response.Result.Aggregations!).Count);
        Assert.Equal(AdmeServiceHelper.HttpClientName, httpClientFactory.LastClientName);
        Assert.Equal("/api/search/v2/query", handler.LastRequest!.RequestUri!.PathAndQuery);
        Assert.Equal(
            """{"kind":["*:*:*:*"],"query":"data.FieldID:Volve*","suggestPhrase":"well","limit":5,"offset":20,"returnedFields":["id"],"aggregateBy":"kind","trackTotalCount":true,"sort":{"field":["data.Name.keyword"],"order":["DESC"],"filter":["data.Nested.Id:1"]},"spatialFilter":{"field":"data.Wgs84Coordinates"},"queryAsOwner":true,"excludedFields":["data.Big"],"highlightedFields":["data.FieldID"]} """.TrimEnd(),
            handler.LastRequestBody);
    }

    [Fact]
    public async Task QueryAsync_OmitsNullOptionalProperties()
    {
        var handler = JsonHandler(HttpStatusCode.OK, """{"results":[],"totalCount":0}""");
        var service = CreateService(handler);

        await service.QueryAsync(
            TestConstants.Endpoint, TestConstants.DataPartition,
            new SearchQueryRequest { Kind = ["*:*:*:*"] }, null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("""{"kind":["*:*:*:*"]}""", handler.LastRequestBody);
    }

    [Fact]
    public async Task QueryAsync_PreservesFalseAndZeroRequestValues()
    {
        var handler = JsonHandler(HttpStatusCode.OK, """{"results":[],"totalCount":0}""");
        var service = CreateService(handler);

        await service.QueryAsync(
            TestConstants.Endpoint, TestConstants.DataPartition,
            new SearchQueryRequest { Kind = ["*:*:*:*"], Offset = 0, TrackTotalCount = false, QueryAsOwner = false },
            null, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            """{"kind":["*:*:*:*"],"offset":0,"trackTotalCount":false,"queryAsOwner":false}""",
            handler.LastRequestBody);
    }

    [Fact]
    public async Task QueryWithCursorAsync_PostsCursorPayloadAndDeserializesCursor()
    {
        var handler = JsonHandler(HttpStatusCode.OK,
            """{"results":[{"id":"record-1"}],"cursor":"NEXT","totalCount":42}""");
        var httpClientFactory = new FakeHttpClientFactory(handler);
        var service = CreateService(httpClientFactory);

        var response = await service.QueryWithCursorAsync(
            TestConstants.Endpoint, TestConstants.DataPartition,
            new SearchCursorRequest
            {
                Kind = [TestConstants.WellKind],
                Limit = 1,
                Cursor = "PREV",
                ReturnedFields = ["id"],
            },
            false,
            TestConstants.Tenant, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("NEXT", response.Result.Cursor);
        Assert.Equal(42, response.Result.TotalCount);
        Assert.Equal(AdmeServiceHelper.NonRetryingHttpClientName, httpClientFactory.LastClientName);
        Assert.Equal("/api/search/v2/query_with_cursor", handler.LastRequest!.RequestUri!.PathAndQuery);
        Assert.Equal(
            $$"""{"kind":["{{TestConstants.WellKind}}"],"limit":1,"returnedFields":["id"],"cursor":"PREV"}""",
            handler.LastRequestBody);
    }

    [Fact]
    public async Task QueryWithCursorAsync_SearchAfter_AddsQueryParameter()
    {
        var handler = JsonHandler(HttpStatusCode.OK, """{"results":[],"totalCount":0}""");
        var httpClientFactory = new FakeHttpClientFactory(handler);
        var service = CreateService(httpClientFactory);

        await service.QueryWithCursorAsync(
            TestConstants.Endpoint,
            TestConstants.DataPartition,
            new SearchCursorRequest { Kind = [TestConstants.WellKind] },
            true,
            null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            "/api/search/v2/query_with_cursor?search_after=true",
            handler.LastRequest!.RequestUri!.PathAndQuery);
        Assert.Equal($$"""{"kind":["{{TestConstants.WellKind}}"]}""", handler.LastRequestBody);
        Assert.Equal(AdmeServiceHelper.HttpClientName, httpClientFactory.LastClientName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(new object[] { new string[0] })]
    [InlineData(new object[] { new[] { "" } })]
    [InlineData(new object[] { new[] { "   " } })]
    public async Task QueryAsync_RejectsMissingKind(string[]? kinds)
    {
        var handler = JsonHandler(HttpStatusCode.OK, """{"results":[]}""");
        var service = CreateService(handler);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => service.QueryAsync(
            TestConstants.Endpoint, TestConstants.DataPartition,
            new SearchQueryRequest { Kind = kinds! }, null,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Null(handler.LastRequest);
    }

    private static SearchService CreateService(StubHttpMessageHandler handler) =>
        new(new EndpointValidator(new SsrfProtectionPolicy(null), NullLogger<EndpointValidator>.Instance, new CommandContextAccessor()), CreateAzureService(), new FakeHttpClientFactory(handler));

    private static SearchService CreateService(IHttpClientFactory httpClientFactory) =>
        new(new EndpointValidator(new SsrfProtectionPolicy(null), NullLogger<EndpointValidator>.Instance, new CommandContextAccessor()), CreateAzureService(), httpClientFactory);

    private static IAzureService CreateAzureService()
    {
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("fake-token", DateTimeOffset.UtcNow.AddHours(1)));
        var azureService = AzureServiceSubstitute.Create();
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        return azureService;
    }

    private static StubHttpMessageHandler JsonHandler(HttpStatusCode status, string content) =>
        new(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json"),
        });
}
