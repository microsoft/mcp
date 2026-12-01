// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Adme.Models;
using Azure.Mcp.Tools.Adme.Models.Search;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.Adme.Services;

public sealed class SearchService(
    IEndpointValidator endpointValidator,
    IAzureService azureService,
    IHttpClientFactory httpClientFactory) : ISearchService
{
    private const string BasePath = "/api/search/v2";

    private readonly IAzureService _azureService = azureService;
    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    public Task<AdmeResponse<SearchQueryResponse>> QueryAsync(
        string endpoint,
        string dataPartition,
        SearchQueryRequest request,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateKinds(request.Kind);
        return AdmeServiceHelper.PostAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            $"{BasePath}/query", request, AdmeServiceJsonContext.Default.SearchQueryRequest,
            AdmeServiceJsonContext.Default.SearchQueryResponse, extraHeaders: null, authAppId,
            cancellationToken: cancellationToken);
    }

    public Task<AdmeResponse<SearchCursorResponse>> QueryWithCursorAsync(
        string endpoint,
        string dataPartition,
        SearchCursorRequest request,
        bool searchAfter,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateKinds(request.Kind);
        return AdmeServiceHelper.PostAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            $"{BasePath}/query_with_cursor{(searchAfter ? "?search_after=true" : string.Empty)}",
            request, AdmeServiceJsonContext.Default.SearchCursorRequest,
            AdmeServiceJsonContext.Default.SearchCursorResponse, extraHeaders: null, authAppId,
            disableRetries: !string.IsNullOrWhiteSpace(request.Cursor),
            cancellationToken);
    }

    private static void ValidateKinds(IReadOnlyList<string> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        if (kinds.Count == 0 || kinds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("At least one non-empty kind is required.", nameof(kinds));
        }
    }
}
