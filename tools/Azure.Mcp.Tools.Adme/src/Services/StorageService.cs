// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Adme.Models;
using Azure.Mcp.Tools.Adme.Models.Storage;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.Adme.Services;

/// <summary>
/// Retrieves OSDU records from the ADME storage service.
/// </summary>
public sealed class StorageService(
    IEndpointValidator endpointValidator,
    IAzureService azureService,
    IHttpClientFactory httpClientFactory) : IStorageService
{
    private const string BasePath = "/api/storage/v2";
    private const string FrameOfReferenceHeader = "frame-of-reference";
    private const string FrameOfReferenceNone = "none";
    private const string FrameOfReferenceNormalized =
        "units=SI;crs=wgs84;elevation=msl;azimuth=true north;dates=utc;";

    private readonly IAzureService _azureService = azureService;
    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    public Task<AdmeResponse<StorageRecord>> GetRecordAsync(
        string endpoint,
        string dataPartition,
        string id,
        long? version,
        IReadOnlyList<string>? attributes,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var path = version is null
            ? $"{BasePath}/records/{Uri.EscapeDataString(id)}"
            : $"{BasePath}/records/{Uri.EscapeDataString(id)}/{version.Value.ToString(CultureInfo.InvariantCulture)}";

        return AdmeServiceHelper.SendAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            AppendAttributes(path, attributes), AdmeServiceJsonContext.Default.StorageRecord, authAppId,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Lists the numeric versions of a record.
    /// </summary>
    public Task<AdmeResponse<RecordVersionsResponse>> ListRecordVersionsAsync(
        string endpoint,
        string dataPartition,
        string id,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return AdmeServiceHelper.SendAsync(endpointValidator,
            _azureService,
            _httpClientFactory,
            endpoint,
            dataPartition,
            tenant,
            $"{BasePath}/records/versions/{Uri.EscapeDataString(id)}",
            AdmeServiceJsonContext.Default.RecordVersionsResponse,
            authAppId,
            cancellationToken: cancellationToken);
    }

    public Task<AdmeResponse<QueryRecordsResponse>> QueryRecordsByKindAsync(
        string endpoint,
        string dataPartition,
        string kind,
        int limit,
        string? cursor,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        var query = new List<KeyValuePair<string, string>>();
        AdmeServiceHelper.Add(query, "kind", kind);
        AdmeServiceHelper.Add(query, "limit", limit.ToString(CultureInfo.InvariantCulture));
        AdmeServiceHelper.Add(query, "cursor", cursor);

        return AdmeServiceHelper.SendAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            AdmeServiceHelper.AppendQuery($"{BasePath}/query/records", query),
            AdmeServiceJsonContext.Default.QueryRecordsResponse,
            authAppId,
            sendJsonContentTypeHint: true,
            cancellationToken);
    }

    public Task<AdmeResponse<FetchRecordsResponse>> FetchRecordsAsync(
        string endpoint,
        string dataPartition,
        IReadOnlyList<string> ids,
        IReadOnlyList<string>? attributes,
        bool frameOfReference,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            throw new ArgumentException("At least one record id is required.", nameof(ids));
        }

        var projecting = attributes is { Count: > 0 };
        var body = new FetchRecordsRequest
        {
            Records = ids,
            Attributes = projecting ? attributes : null,
        };

        return AdmeServiceHelper.PostAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            projecting ? $"{BasePath}/query/records" : $"{BasePath}/query/records:batch",
            body, AdmeServiceJsonContext.Default.FetchRecordsRequest,
            AdmeServiceJsonContext.Default.FetchRecordsResponse,
            projecting ? null : [new(FrameOfReferenceHeader,
                frameOfReference ? FrameOfReferenceNormalized : FrameOfReferenceNone)],
            authAppId,
            cancellationToken: cancellationToken);
    }

    public Task<AdmeResponse<UpsertRecordsResponse>> UpsertRecordsAsync(
        string endpoint,
        string dataPartition,
        IReadOnlyList<StorageRecord> records,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            throw new ArgumentException("At least one record is required.", nameof(records));
        }

        return AdmeServiceHelper.PutAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            $"{BasePath}/records", records.ToArray(), AdmeServiceJsonContext.Default.StorageRecordArray,
            AdmeServiceJsonContext.Default.UpsertRecordsResponse, authAppId, cancellationToken);
    }

    public Task DeleteRecordAsync(
        string endpoint,
        string dataPartition,
        string id,
        string? tenant,
        string? authAppId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return AdmeServiceHelper.DeleteAsync(endpointValidator,
            _azureService, _httpClientFactory, endpoint, dataPartition, tenant,
            $"{BasePath}/records/{Uri.EscapeDataString(id)}", authAppId, cancellationToken);
    }

    private static string AppendAttributes(string path, IReadOnlyList<string>? attributes)
    {
        if (attributes is not { Count: > 0 })
        {
            return path;
        }

        var query = new List<KeyValuePair<string, string>>();
        foreach (var attribute in attributes)
        {
            AdmeServiceHelper.Add(query, "attribute", attribute);
        }

        return AdmeServiceHelper.AppendQuery(path, query);
    }
}
