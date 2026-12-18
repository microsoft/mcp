// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
using Azure.Mcp.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Microsoft.Mcp.Core.Areas.Server;

/// <summary>
/// Extension methods for configuring RegistryServer services.
/// </summary>
/// <remarks>
/// This extension handles the registration of HTTP clients for OAuth-protected registry servers.
/// 
/// For MCP 2026-07-28 compliance, each registry server with OAuthScopes gets a dedicated
/// HttpClient configured with token acquisition. The token handler automatically:
/// - Acquires bearer tokens using the credential provider
/// - Attaches tokens to outbound requests via Authorization header
/// - Implements per-request token refresh as needed
/// 
/// Registry servers should be configured with:
/// - url: HTTPS endpoint (required for OAuth security)
/// - OAuthScopes: list of OAuth scopes required for token acquisition
/// - Issuer validation is performed by the OAuth provider (Entra ID, etc.)
/// - Application type must be registered correctly (confidential vs public client)
/// 
/// Known limitation: MCP 2026-07-28 protocol requires a 'resource' parameter on token
/// requests, but some OAuth providers don't support it. See issue #939 for details.
/// </remarks>
public static class RegistryServerServiceCollectionExtensions
{
    /// <summary>
    /// Add HttpClient for each registry server with OAuthScopes that knows how to fetch its access token.
    /// </summary>
    public static IServiceCollection AddRegistryRoot(this IServiceCollection services, Assembly sourceAssembly, string resourcePattern)
    {
        var registry = RegistryServerHelper.GetRegistryRoot(sourceAssembly, resourcePattern);
        if (registry?.Servers is null)
        {
            // Add an empty RegistryRoot
            services.AddSingleton<IRegistryRoot>(new RegistryRoot());
            return services;
        }

        services.AddHttpClient(ArmSubscriptionTenantResolver.HttpClientName);
        services.TryAddSingleton<ISubscriptionTenantResolver, ArmSubscriptionTenantResolver>();

        foreach (var kvp in registry.Servers)
        {
            if (kvp.Value is not null)
            {
                // Set the name of the server for easier access
                kvp.Value.Name = kvp.Key;
            }

            if (kvp.Value is null || string.IsNullOrWhiteSpace(kvp.Value.Url) || kvp.Value.OAuthScopes is null)
            {
                continue;
            }

            var serverName = kvp.Key;
            var serverUrl = kvp.Value.Url;
            var oauthScopes = kvp.Value.OAuthScopes;
            if (oauthScopes.Length == 0)
            {
                continue;
            }

            services.AddHttpClient(RegistryServerHelper.GetRegistryServerHttpClientName(serverName))
                .AddHttpMessageHandler((sp) =>
                {
                    var provider = sp.GetRequiredService<IAzureTokenCredentialProvider>();
                    // Only force browser fallback for SingleIdentityTokenCredentialProvider
                    // (stdio mode and UseHostingEnvironmentIdentity HTTP mode). In those scenarios
                    // the user's own identity drives auth, so an interactive browser prompt is a
                    // reasonable last resort when silent credentials (AzCLI, WAM, etc.) fail.
                    // For UseOnBehalfOf (HttpOnBehalfOfTokenCredentialProvider) the OBO flow owns
                    // the token exchange — delegate back to the provider as usual.
                    if (provider is SingleIdentityTokenCredentialProvider)
                    {
                        // The signed-in identity's default tenant may not own the subscription a tool call
                        // targets, so request the token from the subscription's tenant, or from AZURE_TENANT_ID.
                        return new AccessTokenHandler(
                            new CustomChainedCredential(forceBrowserFallback: true),
                            oauthScopes,
                            sp.GetRequiredService<ISubscriptionTenantResolver>(),
                            Environment.GetEnvironmentVariable("AZURE_TENANT_ID"));
                    }
                    return new AccessTokenHandler(provider, oauthScopes);
                });
        }

        services.AddSingleton(registry);

        return services;
    }
}
