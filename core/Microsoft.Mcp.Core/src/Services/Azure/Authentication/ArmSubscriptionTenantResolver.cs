// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Mcp.Core.Services.Azure.Authentication;

/// <summary>
/// Finds a subscription's tenant the same way Azure CLI and the Azure SDKs do: an unauthenticated
/// Azure Resource Manager request for the subscription returns 401 with a <c>WWW-Authenticate</c>
/// challenge whose <c>authorization_uri</c> names the owning tenant. No token is sent.
/// </summary>
public sealed partial class ArmSubscriptionTenantResolver(
    IHttpClientFactory httpClientFactory,
    IAzureCloudConfiguration cloudConfiguration,
    ILogger<ArmSubscriptionTenantResolver> logger) : ISubscriptionTenantResolver
{
    internal const string HttpClientName = nameof(ArmSubscriptionTenantResolver);

    private readonly ConcurrentDictionary<string, string> _tenants = new(StringComparer.OrdinalIgnoreCase);

    public async Task<string?> GetTenantIdAsync(string subscriptionId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(subscriptionId, out var subscription))
        {
            return null;
        }

        var key = subscription.ToString();
        if (_tenants.TryGetValue(key, out var cached))
        {
            return cached;
        }

        try
        {
            var uri = new Uri(cloudConfiguration.ArmEnvironment.Endpoint, $"/subscriptions/{key}?api-version=2022-12-01");
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var tenantId = ParseTenantId(response.Headers.WwwAuthenticate);
            if (tenantId is null)
            {
                logger.LogDebug("Azure Resource Manager returned {StatusCode} without a tenant challenge for subscription {Subscription}.",
                    (int)response.StatusCode, key);
                return null;
            }

            _tenants[key] = tenantId;
            return tenantId;
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogDebug(ex, "Couldn't discover the tenant for subscription {Subscription}.", key);
            return null;
        }
    }

    internal static string? ParseTenantId(IEnumerable<AuthenticationHeaderValue> challenges)
    {
        foreach (var challenge in challenges)
        {
            if (!string.Equals(challenge.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || challenge.Parameter is null)
            {
                continue;
            }

            var match = AuthorizationUriTenant().Match(challenge.Parameter);
            if (match.Success && Guid.TryParse(match.Groups["tenant"].Value, out var tenant))
            {
                return tenant.ToString();
            }
        }

        return null;
    }

    [GeneratedRegex("""authorization_uri="https://[^/"]+/(?<tenant>[^/"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex AuthorizationUriTenant();
}
