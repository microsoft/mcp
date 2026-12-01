// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;

namespace Azure.Mcp.Tools.Kusto.Services;

public sealed class KustoClient(
    string clusterUri,
    TokenCredential tokenCredential,
    string userAgent,
    IAzureService azureService)
{
    // Valid Kusto cluster domain suffixes from official Kusto endpoints configuration
    private static readonly string[] s_validKustoDomainSuffixes =
    [
        // Public cloud
        ".dxp.aad.azure.com",
        ".dxp-dev.aad.azure.com",
        ".kusto.azuresynapse.net",
        ".kusto.windows.net",
        ".kustodev.azuresynapse-dogfood.net",
        ".kustodev.windows.net",
        ".kustomfa.windows.net",
        ".kusto.data.microsoft.com",
        ".kusto.fabric.microsoft.com",
        ".arg.core.windows.net", // Azure Resource Graph Kusto endpoints: https://github.com/microsoft/mcp/issues/4028
        ".adx.loganalytics.azure.com",
        ".adx.applicationinsights.azure.com",
        ".adx.monitor.azure.com",
        // US Government
        ".kusto.usgovcloudapi.net",
        ".kustomfa.usgovcloudapi.net",
        ".adx.loganalytics.azure.us",
        ".adx.applicationinsights.azure.us",
        ".adx.monitor.azure.us",
        // China
        ".kusto.azuresynapse.azure.cn",
        ".kusto.chinacloudapi.cn",
        ".kustomfa.chinacloudapi.cn",
        ".adx.loganalytics.azure.cn",
        ".adx.applicationinsights.azure.cn",
        ".adx.monitor.azure.cn",
        // Germany
        ".kusto.sovcloud-api.de",
        ".kustomfa.sovcloud-api.de"
    ];

    // Exact hostnames that are valid Kusto endpoints
    private static readonly HashSet<string> s_validKustoHostnames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Public cloud
        "kusto.aria.microsoft.com",
        "eu.kusto.aria.microsoft.com",
        "ade.applicationinsights.io",
        "ade.loganalytics.io",
        "adx.aimon.applicationinsights.azure.com",
        "adx.applicationinsights.azure.com",
        "adx.loganalytics.azure.com",
        "adx.monitor.azure.com",
        // US Government
        "adx.applicationinsights.azure.us",
        "adx.loganalytics.azure.us",
        "adx.monitor.azure.us",
        // China
        "adx.applicationinsights.azure.cn",
        "adx.loganalytics.azure.cn",
        "adx.monitor.azure.cn",
        // Germany
        "adx.applicationinsights.azure.de",
        "adx.loganalytics.azure.de",
        "adx.monitor.azure.de"
    };

    private const string QueryEndpointPath = "/v1/rest/query";
    private const string ManagementEndpointPath = "/v1/rest/mgmt";

    private readonly string _clusterUri = ValidateAndNormalizeClusterUri(clusterUri);
    private readonly TokenCredential _tokenCredential = tokenCredential;
    // Tokens are cached only within this client instance. Cross-call reuse depends
    // on KustoService's ICacheService: stdio retains clients when caching is enabled;
    // the current HTTP cache is a no-op, so clients are not reused across calls.
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private AccessToken _accessToken;
    private readonly string _userAgent = userAgent;
    private readonly IAzureService _azureService = azureService;
    private static readonly TimeSpan s_httpClientTimeout = TimeSpan.FromSeconds(240);
    private static readonly TimeSpan s_tokenRefreshBuffer = TimeSpan.FromMinutes(5);
    private static readonly string s_application = "AzureMCP";
    private static readonly string s_clientRequestIdPrefix = "AzMcp";

    /// <summary>
    /// Validates that the cluster URI is a valid Azure Data Explorer endpoint.
    /// Prevents SSRF attacks by rejecting arbitrary URLs.
    /// </summary>
    /// <remarks>
    /// A path is allowed because the Azure Monitor ADX proxy endpoints (for example
    /// <c>https://ade.loganalytics.io/subscriptions/.../workspaces/name</c>) carry the target
    /// resource in the path. A query string, fragment, or user info is rejected because the REST
    /// endpoint path is appended to the cluster URI, and any of those would change the request target.
    /// </remarks>
    internal static string ValidateAndNormalizeClusterUri(string clusterUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clusterUri, nameof(clusterUri));

        // Normalize: remove trailing slash
        var normalizedUri = clusterUri.TrimEnd('/');

        if (!Uri.TryCreate(normalizedUri, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException(
                $"Invalid Kusto cluster URI format: '{clusterUri}'",
                nameof(clusterUri));
        }

        // Must be HTTPS
        if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Kusto cluster URI must use HTTPS scheme.",
                nameof(clusterUri));
        }

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException(
                "Kusto cluster URI must not contain a query string or fragment.",
                nameof(clusterUri));
        }

        if (HasUserInfo(normalizedUri, uri))
        {
            throw new ArgumentException(
                "Kusto cluster URI must not contain user info.",
                nameof(clusterUri));
        }

        // Validate it's a legitimate Kusto cluster domain using simple string matching
        if (!IsValidKustoHost(uri.Host))
        {
            throw new ArgumentException(
                $"Invalid Kusto cluster URI. Must be a valid Azure Data Explorer cluster endpoint (e.g., https://clustername.region.kusto.windows.net). Received host: '{uri.Host}'",
                nameof(clusterUri));
        }

        return normalizedUri;
    }

    /// <summary>
    /// Detects user info in the authority, including an empty user info segment such as
    /// <c>https://@host</c>, which <see cref="Uri.UserInfo"/> reports as empty.
    /// </summary>
    private static bool HasUserInfo(string rawUri, Uri uri)
    {
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return true;
        }

        var schemeSeparator = rawUri.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparator < 0)
        {
            return false;
        }

        var authorityStart = schemeSeparator + 3;
        var authorityEnd = rawUri.IndexOfAny(['/', '?', '#', '\\'], authorityStart);
        var authority = authorityEnd < 0 ? rawUri.AsSpan(authorityStart) : rawUri.AsSpan(authorityStart, authorityEnd - authorityStart);
        return authority.Contains('@');
    }

    /// <summary>
    /// Checks if the host is a valid Kusto cluster domain.
    /// Uses simple string matching instead of regex to avoid ReDoS attacks.
    /// </summary>
    private static bool IsValidKustoHost(string host)
    {
        // Check for exact hostname match first (O(1) lookup with HashSet)
        if (s_validKustoHostnames.Contains(host))
        {
            return true;
        }

        // Check if host ends with one of the valid Kusto domain suffixes
        var matchedSuffix = Array.Find(s_validKustoDomainSuffixes,
            suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        if (matchedSuffix == null)
        {
            return false;
        }

        // Extract the cluster name part (everything before the suffix)
        var clusterPart = host[..^matchedSuffix.Length];

        // Cluster part must not be empty
        if (string.IsNullOrEmpty(clusterPart))
        {
            return false;
        }

        // Validate cluster part contains only valid hostname characters
        // Split by dots and validate each segment
        var segments = clusterPart.Split('.');

        // Validate each segment contains only valid characters
        foreach (var segment in segments)
        {
            if (!IsValidHostnameSegment(segment))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Validates a hostname segment contains only alphanumeric characters and hyphens,
    /// starts with an alphanumeric character, and is not empty.
    /// </summary>
    private static bool IsValidHostnameSegment(string segment)
    {
        if (string.IsNullOrEmpty(segment))
        {
            return false;
        }

        // Must start with alphanumeric
        if (!char.IsLetterOrDigit(segment[0]))
        {
            return false;
        }

        // All characters must be alphanumeric or hyphen
        foreach (var c in segment)
        {
            if (!char.IsLetterOrDigit(c) && c != '-')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Determines the appropriate Kusto token scope based on the cluster URI domain.
    /// </summary>
    private string GetKustoScope()
    {
        var uri = new Uri(_clusterUri);
        var host = uri.Host;

        if (host.EndsWith(".chinacloudapi.cn", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".azure.cn", StringComparison.OrdinalIgnoreCase))
        {
            return "https://kusto.kusto.chinacloudapi.cn/.default";
        }

        if (host.EndsWith(".usgovcloudapi.net", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".azure.us", StringComparison.OrdinalIgnoreCase))
        {
            return "https://kusto.kusto.usgovcloudapi.net/.default";
        }

        return "https://kusto.kusto.windows.net/.default";
    }

    public Task<KustoResult> ExecuteQueryCommandAsync(string database, string text, CancellationToken cancellationToken)
        => ExecuteCommandAsync(BuildRequestUri(_clusterUri, QueryEndpointPath), database, text, cancellationToken);

    public Task<KustoResult> ExecuteControlCommandAsync(string database, string text, CancellationToken cancellationToken)
        => ExecuteCommandAsync(BuildRequestUri(_clusterUri, ManagementEndpointPath), database, text, cancellationToken);

    /// <summary>
    /// Appends a REST endpoint path to a validated cluster URI. The cluster URI has no query,
    /// fragment, or trailing slash, so the result always targets <c>{cluster}{endpointPath}</c>.
    /// </summary>
    internal static Uri BuildRequestUri(string normalizedClusterUri, string endpointPath)
    {
        var requestUri = new Uri(normalizedClusterUri + endpointPath, UriKind.Absolute);
        if (!requestUri.AbsolutePath.EndsWith(endpointPath, StringComparison.Ordinal) ||
            !string.IsNullOrEmpty(requestUri.Query) ||
            !string.IsNullOrEmpty(requestUri.Fragment))
        {
            throw new InvalidOperationException($"Kusto request URI does not target the '{endpointPath}' endpoint.");
        }

        return requestUri;
    }

    private async Task<KustoResult> ExecuteCommandAsync(Uri uri, string database, string text, CancellationToken cancellationToken)
    {
        var httpRequest = await GenerateRequestAsync(uri, database, text, cancellationToken).ConfigureAwait(false);
        var client = _azureService.GetClient();
        client.Timeout = s_httpClientTimeout;
        return await SendRequestAsync(client, httpRequest, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpRequestMessage> GenerateRequestAsync(Uri uri, string database, string text, CancellationToken cancellationToken)
    {
        var clientRequestId = s_clientRequestIdPrefix + Guid.NewGuid().ToString();
        var accessToken = await GetAccessTokenAsync(clientRequestId, cancellationToken).ConfigureAwait(false);
        var httpRequest = new HttpRequestMessage(HttpMethod.Post, uri);
        httpRequest.Headers.Authorization = new("bearer", accessToken.Token);
        httpRequest.Headers.Add("User-Agent", _userAgent);
        httpRequest.Headers.Add("x-ms-client-request-id", clientRequestId);
        httpRequest.Headers.Add("x-ms-app", s_application);
        httpRequest.Headers.Add("x-ms-client-version", "Kusto.Client.Light");
        httpRequest.Headers.Accept.Add(new("application/json"));

        var body = new JsonObject
        {
            { "db", database },
            { "csl", text }
        };
        var properties = new JsonObject
        {
            { "ClientRequestId", clientRequestId }
        };
        body.Add("properties", properties);
        var bodyStr = body.ToJsonString();
        httpRequest.Content = new StringContent(bodyStr);
        httpRequest.Content.Headers.ContentType = new("application/json", "utf-8");
        return httpRequest;
    }

    private async Task<AccessToken> GetAccessTokenAsync(string clientRequestId, CancellationToken cancellationToken)
    {
        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = DateTimeOffset.UtcNow;
            if (_accessToken.ExpiresOn <= now + s_tokenRefreshBuffer ||
                _accessToken.RefreshOn <= now)
            {
                var tokenRequestContext = new TokenRequestContext([GetKustoScope()], clientRequestId);
                _accessToken = await _tokenCredential.GetTokenAsync(tokenRequestContext, cancellationToken).ConfigureAwait(false);
            }

            return _accessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static async Task<KustoResult> SendRequestAsync(HttpClient httpClient, HttpRequestMessage httpRequest, CancellationToken cancellationToken)
    {
        var httpResponse = await httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, cancellationToken);
        if (!httpResponse.IsSuccessStatusCode)
        {
            string errorContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"Request failed with status code {httpResponse.StatusCode}: {errorContent}");
        }
        return KustoResult.FromHttpResponseMessage(httpResponse);
    }
}
