// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net.Http.Headers;
using Azure.Core;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Azure.Mcp.Core;

/// <summary>
/// <see cref="DelegatingHandler"/> that adds a Bearer access token to each outgoing request.
/// </summary>
public sealed class AccessTokenHandler : DelegatingHandler
{
    private readonly IAzureTokenCredentialProvider? _tokenCredentialProvider;
    private readonly TokenCredential? _credential;
    private readonly string[] _oauthScopes;
    private readonly ISubscriptionTenantResolver? _tenantResolver;
    private readonly string? _tenantId;

    public AccessTokenHandler(IAzureTokenCredentialProvider tokenCredentialProvider, string[] oauthScopes)
    {
        _tokenCredentialProvider = tokenCredentialProvider;
        _oauthScopes = oauthScopes;
    }

    /// <summary>
    /// Creates a handler that gets tokens from <paramref name="credential"/>.
    /// </summary>
    /// <param name="credential">The credential for the signed-in identity.</param>
    /// <param name="oauthScopes">The scopes to request.</param>
    /// <param name="tenantResolver">
    /// When set, a <c>tools/call</c> request that targets a subscription gets a token from that subscription's tenant,
    /// instead of the credential's default tenant.
    /// </param>
    /// <param name="tenantId">When set, every token is requested from this tenant and subscriptions aren't resolved.</param>
    public AccessTokenHandler(TokenCredential credential, string[] oauthScopes, ISubscriptionTenantResolver? tenantResolver = null, string? tenantId = null)
    {
        _credential = credential;
        _oauthScopes = oauthScopes;
        _tenantResolver = tenantResolver;
        _tenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;
    }

    /// <summary>
    /// Sends an HTTP request with a Bearer access token fetched using the embedded <see cref="IAzureTokenCredentialProvider"/>.
    /// This method will overwrite the Authorization header if it already exist on the request.
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        TokenCredential credential = _credential
            ?? await _tokenCredentialProvider!.GetTokenCredentialAsync(tenantId: null, cancellationToken);
        var tenantId = _credential is null ? null : await GetTenantIdAsync(request, cancellationToken);
        var tokenContext = new TokenRequestContext(_oauthScopes, tenantId: tenantId);
        var token = await credential.GetTokenAsync(tokenContext, cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<string?> GetTenantIdAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_tenantId is not null)
        {
            return _tenantId;
        }

        if (_tenantResolver is null
            || request.Method != HttpMethod.Post
            || request.Content?.Headers.ContentType?.MediaType is not { } mediaType
            || !mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // ReadAsStringAsync buffers the content, so it is still sent unchanged.
        var body = await request.Content.ReadAsStringAsync(cancellationToken);
        return ToolCallSubscriptionReader.GetSubscriptionId(body) is { } subscriptionId
            ? await _tenantResolver.GetTenantIdAsync(subscriptionId, cancellationToken)
            : null;
    }
}
