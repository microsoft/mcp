// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Microsoft.Identity.Abstractions;
using Microsoft.Mcp.Core.Areas.Server.Options;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;

namespace Microsoft.Mcp.Core.Areas.Server;

/// <summary>
/// Builds OAuth 2.0 Protected Resource Metadata (RFC 9728) values for the remote HTTP MCP endpoint.
/// </summary>
internal static class OAuthProtectedResourceMetadataHelper
{
    public const string DelegatedScope = "Mcp.Tools.ReadWrite";
    public const string DefaultInstance = "https://login.microsoftonline.com";
    public const string ResourceDocumentation = "https://github.com/Microsoft/mcp";
    public const string WellKnownPath = "/.well-known/oauth-protected-resource";

    private const string ConfigurationSectionName = "McpServer";
    private static readonly string[] s_reservedPathPrefixes = ["/.well-known", "/health"];

    /// <summary>
    /// Gets the MCP endpoint path from the configured public resource URI.
    /// </summary>
    /// <param name="resource">The configured protected resource identifier.</param>
    /// <returns>The normalized endpoint path, or an empty string when no resource path is configured.</returns>
    public static string GetEndpointPath(string? resource)
    {
        if (ValidateResource(resource) is not string validatedResource)
        {
            return string.Empty;
        }

        return GetEndpointPathFromValidatedResource(
            validatedResource,
            new Uri(validatedResource, UriKind.Absolute));
    }

    /// <summary>
    /// Validates the configured public resource identifier.
    /// </summary>
    /// <param name="value">The configured protected resource identifier.</param>
    /// <returns>The validated resource identifier, or <see langword="null"/> when it is not configured.</returns>
    public static string? ValidateResource(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string resource = value.Trim();
        if (!Uri.TryCreate(resource, UriKind.Absolute, out Uri? uri)
            || !IsAllowedScheme(uri)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidOperationException(
                $"{ConfigurationSectionName}:Resource must be an absolute 'https' URI without query, fragment, or user info ('http' is only allowed for loopback hosts).");
        }

        _ = GetEndpointPathFromValidatedResource(resource, uri);
        return resource;
    }

    /// <summary>
    /// Validates configured authorization server issuer identifiers.
    /// </summary>
    /// <param name="values">The configured issuer identifiers.</param>
    /// <returns>The validated issuer identifiers.</returns>
    public static string[] ValidateAuthorizationServers(string[] values)
    {
        foreach (string value in values)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment)
                || !string.IsNullOrEmpty(uri.UserInfo))
            {
                throw new InvalidOperationException(
                    $"Each {ConfigurationSectionName}:AuthorizationServers entry must be an absolute 'https' issuer identifier without query, fragment, or user info.");
            }
        }

        return values;
    }

    /// <summary>
    /// Validates the configured HTTP endpoint options.
    /// </summary>
    /// <param name="options">The options to validate.</param>
    /// <returns><see langword="true"/> when the options are valid.</returns>
    public static bool ValidateOptions(McpHttpEndpointOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _ = ValidateResource(options.Resource);
        _ = ValidateAuthorizationServers(options.AuthorizationServers ?? []);
        return true;
    }

    /// <summary>
    /// Determines whether configured authorization servers are paired with a root MCP endpoint.
    /// </summary>
    /// <param name="options">The HTTP endpoint configuration.</param>
    /// <returns><see langword="true"/> when authorization servers are configured and the endpoint path is root.</returns>
    public static bool ShouldWarnAboutRootEndpoint(McpHttpEndpointOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.AuthorizationServers is { Length: > 0 }
            && string.IsNullOrEmpty(GetEndpointPath(options.Resource));
    }

    /// <summary>
    /// Configures MCPAuthenticationOptions from the server's endpoint and Azure AD settings rather
    /// than a offering user a separate configuration in order to avoid values that can drift apart/limit configuration to simplify setup.
    /// When configured, McpHttpEndpointOptions resource URI determines the advertised resource and scope base
    /// as well as the MCP route, and AuthorizationServers overrides the value returned during discovery. Otherwise, request- and Azure AD-derived defaults are
    /// preserved.
    /// </summary>
    /// <param name="authenticationOptions">The MCP SDK authentication options to configure.</param>
    /// <param name="endpointOptions">The HTTP endpoint configuration.</param>
    /// <param name="azureAdOptions">The Microsoft Entra application configuration.</param>
    public static void ConfigureAuthenticationOptions(
        McpAuthenticationOptions authenticationOptions,
        McpHttpEndpointOptions endpointOptions,
        MicrosoftIdentityApplicationOptions azureAdOptions,
        bool enableForwardedHeaders = false)
    {
        authenticationOptions.ResourceMetadata = CreateMetadata(
            endpointOptions.AuthorizationServers ?? [],
            endpointOptions.Resource,
            azureAdOptions.ClientId,
            azureAdOptions.TenantId,
            azureAdOptions.Instance);

        if (GetConfiguredMetadataUri(endpointOptions.Resource) is Uri metadataUri)
        {
            // The SDK requires the request scheme and host to match an absolute metadata URI. Behind a
            // TLS-terminating proxy the request arrives over http, so when forwarded headers are enabled
            // match on the path only. The metadata content and the challenge URL (see
            // GetChallengeMetadataUrl) still use the configured public resource.
            authenticationOptions.ResourceMetadataUri = enableForwardedHeaders
                ? new Uri(metadataUri.AbsolutePath, UriKind.Relative)
                : metadataUri;
        }
        else if (enableForwardedHeaders)
        {
            authenticationOptions.Events ??= new McpAuthenticationEvents();
            authenticationOptions.Events.OnResourceMetadataRequest = context =>
            {
                string resource = GetRequestResource(context.HttpContext.Request, enableForwardedHeaders);
                context.ResourceMetadata = CreateMetadata(
                    endpointOptions.AuthorizationServers ?? [],
                    resource,
                    azureAdOptions.ClientId,
                    azureAdOptions.TenantId,
                    azureAdOptions.Instance,
                    scopeResource: azureAdOptions.ClientId);
                return Task.CompletedTask;
            };
        }
    }

    /// <summary>
    /// Gets the absolute metadata URL for an explicitly configured protected resource.
    /// </summary>
    /// <param name="resource">The configured protected resource identifier.</param>
    /// <returns>The configured metadata URL, or <see langword="null"/> when no resource is configured.</returns>
    public static Uri? GetConfiguredMetadataUri(string? resource)
    {
        if (ValidateResource(resource) is not string validatedResource)
        {
            return null;
        }

        Uri resourceUri = new(validatedResource, UriKind.Absolute);
        string resourcePath = GetEndpointPath(validatedResource);
        return new Uri(
            $"{resourceUri.GetLeftPart(UriPartial.Authority)}{WellKnownPath}{resourcePath}",
            UriKind.Absolute);
    }

    /// <summary>
    /// Gets the metadata URL to advertise in 401 challenges when forwarded headers are enabled.
    /// </summary>
    /// <param name="request">The current HTTP request.</param>
    /// <param name="resource">The configured protected resource identifier.</param>
    /// <returns>The configured metadata URL, or the request-derived URL when no resource is configured.</returns>
    public static string GetChallengeMetadataUrl(HttpRequest request, string? resource) =>
        GetConfiguredMetadataUri(resource)?.AbsoluteUri
            ?? GetRequestResource(request, enableForwardedHeaders: true) + WellKnownPath;

    /// <summary>
    /// Creates the request-derived resource URI, optionally using the forwarded scheme.
    /// </summary>
    /// <param name="request">The current HTTP request.</param>
    /// <param name="enableForwardedHeaders">Whether to honor <c>X-Forwarded-Proto</c>.</param>
    /// <returns>The request's externally visible origin.</returns>
    public static string GetRequestResource(HttpRequest request, bool enableForwardedHeaders)
    {
        string scheme = request.Scheme;
        if (enableForwardedHeaders
            && request.Headers.TryGetValue("X-Forwarded-Proto", out var forwardedProto)
            && forwardedProto.FirstOrDefault() is string forwardedProtoValue)
        {
            string firstProto = forwardedProtoValue.Split(',')[0].Trim();
            if (string.Equals(firstProto, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                scheme = Uri.UriSchemeHttps;
            }
            else if (string.Equals(firstProto, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                scheme = Uri.UriSchemeHttp;
            }
        }

        return $"{scheme}://{request.Host}";
    }

    /// <summary>
    /// Replaces the resource metadata URL in the MCP authentication challenge.
    /// </summary>
    /// <param name="challengeHeaders">The existing authentication challenge header values.</param>
    /// <param name="metadataUrl">The externally visible metadata URL.</param>
    /// <returns>The challenge header values with the metadata URL replaced.</returns>
    public static StringValues UpdateResourceMetadataChallenge(StringValues challengeHeaders, string metadataUrl)
    {
        const string ResourceMetadataParameter = "resource_metadata=\"";
        string[] updatedHeaders = new string[challengeHeaders.Count];
        bool updated = false;
        for (int i = 0; i < challengeHeaders.Count; i++)
        {
            string header = challengeHeaders[i] ?? string.Empty;
            int valueStart = header.IndexOf(ResourceMetadataParameter, StringComparison.OrdinalIgnoreCase);
            if (valueStart >= 0)
            {
                valueStart += ResourceMetadataParameter.Length;
                int valueEnd = header.IndexOf('"', valueStart);
                if (valueEnd >= 0)
                {
                    header = header[..valueStart] + metadataUrl + header[valueEnd..];
                    updated = true;
                }
            }

            updatedHeaders[i] = header;
        }

        return updated ? updatedHeaders : challengeHeaders;
    }

    /// <summary>
    /// Creates the protected resource metadata document.
    /// </summary>
    /// <param name="authorizationServers">Configured authorization server issuer identifiers.</param>
    /// <param name="resource">The configured protected resource identifier, if any.</param>
    /// <param name="clientId">The protected resource application's client ID.</param>
    /// <param name="tenantId">The tenant ID used by the protected resource.</param>
    /// <param name="instance">The identity platform instance used by the protected resource.</param>
    /// <returns>The metadata document configured for the MCP SDK handler.</returns>
    public static ProtectedResourceMetadata CreateMetadata(
        string[] authorizationServers,
        string? resource,
        string? clientId,
        string? tenantId,
        string? instance) =>
        CreateMetadata(
            authorizationServers,
            resource,
            clientId,
            tenantId,
            instance,
            scopeResource: null);

    private static ProtectedResourceMetadata CreateMetadata(
        string[] authorizationServers,
        string? resource,
        string? clientId,
        string? tenantId,
        string? instance,
        string? scopeResource)
    {
        string authorityInstance = instance?.TrimEnd('/') ?? DefaultInstance;

        return new ProtectedResourceMetadata
        {
            Resource = resource,
            AuthorizationServers = authorizationServers.Length > 0
                ? [.. authorizationServers]
                : [$"{authorityInstance}/{tenantId}/v2.0"],

            // Only delegated permissions for user principal authorization are listed here.
            // Clients with users send these scopes to the identity platform to acquire an
            // access token. Service principals are expected to request the Entra-specific
            // `app-id/.default` scope and rely on app roles (Mcp.Tools.ReadWrite.All) instead.
            // The configured resource is the Application ID URI for the documented setup.
            ScopesSupported = [$"{(scopeResource ?? resource)?.TrimEnd('/') ?? clientId}/{DelegatedScope}"],
            BearerMethodsSupported = ["header"],
            ResourceDocumentation = ResourceDocumentation
        };
    }

    private static bool IsAllowedScheme(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);

    private static string GetEndpointPathFromValidatedResource(string resource, Uri resourceUri)
    {
        int schemeSeparator = resource.IndexOf("://", StringComparison.Ordinal);
        int pathStart = resource.IndexOf('/', schemeSeparator + 3);
        string configuredPath = pathStart < 0 ? string.Empty : resource[pathStart..];
        string path = configuredPath.TrimEnd('/');
        if (path.Length > 0
            && (!path.StartsWith('/')
                || path.IndexOfAny(['?', '#', '{', '}', '*', '\\']) >= 0
                || path.Contains("//", StringComparison.Ordinal)
                || path.Split('/').Any(segment => segment is "." or "..")))
        {
            throw new InvalidOperationException(
                $"{ConfigurationSectionName}:Resource path must be a valid absolute URL path without query, fragment, route parameters, or dot segments.");
        }

        path = resourceUri.AbsolutePath;
        if (path == "/")
        {
            return string.Empty;
        }

        path = path.TrimEnd('/');
        foreach (string reserved in s_reservedPathPrefixes)
        {
            if (path.Equals(reserved, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(reserved + "/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"{ConfigurationSectionName}:Resource path must not use the reserved path '{reserved}'.");
            }
        }

        return path;
    }
}
