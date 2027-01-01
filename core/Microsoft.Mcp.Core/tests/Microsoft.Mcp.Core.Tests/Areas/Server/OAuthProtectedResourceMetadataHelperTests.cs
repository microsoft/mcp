// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.Identity.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Options;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Areas.Server;

public sealed class OAuthProtectedResourceMetadataHelperTests
{
    private static McpHttpEndpointOptions CreateOptions(params (string Key, string Value)[] values)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();
        McpHttpEndpointOptions options = new();
        configuration.GetSection(McpHttpEndpointOptions.SectionName).Bind(options);
        Assert.True(OAuthProtectedResourceMetadataHelper.ValidateOptions(options));
        return options;
    }

    [Fact]
    public void DefaultSettings_PreserveExistingMetadataValues()
    {
        McpHttpEndpointOptions options = CreateOptions();
        ProtectedResourceMetadata metadata = OAuthProtectedResourceMetadataHelper.CreateMetadata(
            options.AuthorizationServers,
            options.Resource,
            "client-id",
            "tenant-id",
            "https://login.microsoftonline.com/");

        Assert.Equal(string.Empty, OAuthProtectedResourceMetadataHelper.GetEndpointPath(options.Resource));
        Assert.Null(metadata.Resource);
        Assert.Equal(["https://login.microsoftonline.com/tenant-id/v2.0"], metadata.AuthorizationServers);
        Assert.Equal(["client-id/Mcp.Tools.ReadWrite"], metadata.ScopesSupported);

        McpAuthenticationOptions authenticationOptions = new();
        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            authenticationOptions,
            options,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com/"
            });

        Assert.Null(authenticationOptions.ResourceMetadata?.Resource);
        Assert.Null(authenticationOptions.ResourceMetadataUri);
    }

    [Fact]
    public void ResourcePath_DeterminesEndpointPath()
    {
        Assert.Equal("/mcp", OAuthProtectedResourceMetadataHelper.GetEndpointPath("https://mcp.contoso.com/mcp/"));
        Assert.Equal(string.Empty, OAuthProtectedResourceMetadataHelper.GetEndpointPath("https://mcp.contoso.com/"));
        Assert.Equal(string.Empty, OAuthProtectedResourceMetadataHelper.GetEndpointPath(null));
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("https://mcp.contoso.com/", true, true)]
    [InlineData("https://mcp.contoso.com/mcp", true, false)]
    [InlineData(null, false, false)]
    public void ShouldWarnAboutRootEndpoint_OnlyWhenAuthorizationServersAreConfigured(
        string? resource,
        bool hasAuthorizationServers,
        bool expected)
    {
        McpHttpEndpointOptions options = new()
        {
            Resource = resource,
            AuthorizationServers = hasAuthorizationServers ? ["https://login.contoso.com/tenant/v2.0"] : []
        };

        Assert.Equal(expected, OAuthProtectedResourceMetadataHelper.ShouldWarnAboutRootEndpoint(options));
    }

    [Theory]
    [InlineData("https://mcp.contoso.com/mcp", "/mcp")]
    [InlineData("https://mcp.contoso.com/mcp/", "/mcp")]
    [InlineData("https://mcp.contoso.com/", "")]
    public void ConfiguredResource_PreservesResourceAndEndpointPath(
        string resource,
        string expectedResourcePath)
    {
        McpHttpEndpointOptions options = CreateOptions(
            ("McpServer:Resource", resource),
            ("McpServer:AuthorizationServers:0", "https://login.contoso.com/tenant/v2.0"));
        McpAuthenticationOptions authenticationOptions = new();

        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            authenticationOptions,
            options,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com"
            });

        Assert.Equal(expectedResourcePath, OAuthProtectedResourceMetadataHelper.GetEndpointPath(resource));
        Assert.Equal(resource, authenticationOptions.ResourceMetadata?.Resource);
        Assert.Equal(
            $"https://mcp.contoso.com/.well-known/oauth-protected-resource{expectedResourcePath}",
            authenticationOptions.ResourceMetadataUri?.AbsoluteUri);
        Assert.Equal(["https://login.contoso.com/tenant/v2.0"], authenticationOptions.ResourceMetadata?.AuthorizationServers);
        Assert.Equal(
            [$"{resource.TrimEnd('/')}/Mcp.Tools.ReadWrite"],
            authenticationOptions.ResourceMetadata?.ScopesSupported);
    }

    [Fact]
    public async Task SdkHandler_UsesForwardedProtoForDefaultMetadataWithoutChangingRequest()
    {
        McpHttpEndpointOptions endpointOptions = CreateOptions();
        McpAuthenticationOptions configuredOptions = new();
        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            configuredOptions,
            endpointOptions,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com"
            },
            enableForwardedHeaders: true);
        ServiceProvider services = CreateSdkServices(configuredOptions);

        try
        {
            DefaultHttpContext metadataContext = CreateContext(
                services,
                HttpMethods.Get,
                "/.well-known/oauth-protected-resource",
                scheme: "http",
                forwardedProto: "https, http");
            IAuthenticationRequestHandler metadataHandler = await GetMcpHandlerAsync(services, metadataContext);
            Assert.True(await metadataHandler.HandleRequestAsync());

            metadataContext.Response.Body.Position = 0;
            using JsonDocument metadata = await JsonDocument.ParseAsync(
                metadataContext.Response.Body,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("https://mcp.contoso.com", metadata.RootElement.GetProperty("resource").GetString());
            Assert.Equal(
                "client-id/Mcp.Tools.ReadWrite",
                metadata.RootElement.GetProperty("scopes_supported")[0].GetString());
            Assert.Equal("http", metadataContext.Request.Scheme);

            StringValues challenge = OAuthProtectedResourceMetadataHelper.UpdateResourceMetadataChallenge(
                "Bearer realm=\"mcp.contoso.com\", resource_metadata=\"http://mcp.contoso.com/.well-known/oauth-protected-resource\", error=\"invalid_token\"",
                "https://mcp.contoso.com/.well-known/oauth-protected-resource");
            Assert.Equal(
                "Bearer realm=\"mcp.contoso.com\", resource_metadata=\"https://mcp.contoso.com/.well-known/oauth-protected-resource\", error=\"invalid_token\"",
                challenge.ToString());
            Assert.Equal(
                "Bearer error=\"invalid_token\"",
                OAuthProtectedResourceMetadataHelper.UpdateResourceMetadataChallenge(
                    "Bearer error=\"invalid_token\"",
                    "https://mcp.contoso.com/.well-known/oauth-protected-resource").ToString());
        }
        finally
        {
            await services.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SdkHandler_ConfiguredResourceBehindProxy_ServesMetadataOnlyWithForwardedHeaders(bool enableForwardedHeaders)
    {
        McpHttpEndpointOptions endpointOptions = CreateOptions(("McpServer:Resource", "https://mcp.contoso.com/mcp"));
        McpAuthenticationOptions configuredOptions = new();
        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            configuredOptions,
            endpointOptions,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com"
            },
            enableForwardedHeaders);
        ServiceProvider services = CreateSdkServices(configuredOptions);

        try
        {
            DefaultHttpContext metadataContext = CreateContext(
                services,
                HttpMethods.Get,
                "/.well-known/oauth-protected-resource/mcp",
                scheme: "http",
                forwardedProto: "https");
            metadataContext.Request.Host = new HostString("internal-app:8080");
            IAuthenticationRequestHandler metadataHandler = await GetMcpHandlerAsync(services, metadataContext);

            Assert.Equal(enableForwardedHeaders, await metadataHandler.HandleRequestAsync());
            if (!enableForwardedHeaders)
            {
                return;
            }

            metadataContext.Response.Body.Position = 0;
            using JsonDocument metadata = await JsonDocument.ParseAsync(
                metadataContext.Response.Body,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("https://mcp.contoso.com/mcp", metadata.RootElement.GetProperty("resource").GetString());
            Assert.Equal("http", metadataContext.Request.Scheme);

            DefaultHttpContext challengeContext = CreateContext(services, HttpMethods.Post, "/mcp", scheme: "http");
            challengeContext.Request.Host = new HostString("internal-app:8080");
            IAuthenticationHandler challengeHandler = await GetMcpHandlerAsync(services, challengeContext);
            await challengeHandler.ChallengeAsync(new AuthenticationProperties());

            Assert.Equal(
                "Bearer resource_metadata=\"https://mcp.contoso.com/.well-known/oauth-protected-resource/mcp\"",
                OAuthProtectedResourceMetadataHelper.UpdateResourceMetadataChallenge(
                    challengeContext.Response.Headers.WWWAuthenticate,
                    OAuthProtectedResourceMetadataHelper.GetChallengeMetadataUrl(
                        challengeContext.Request,
                        endpointOptions.Resource)).ToString());
        }
        finally
        {
            await services.DisposeAsync();
        }
    }

    [Fact]
    public async Task SdkHandler_ServesConfiguredMetadataAndAdvertisesItInChallenge()
    {
        McpHttpEndpointOptions endpointOptions = CreateOptions(
            ("McpServer:Resource", "https://mcp.contoso.com/mcp/"),
            ("McpServer:AuthorizationServers:0", "https://login.contoso.com/tenant/v2.0"));
        McpAuthenticationOptions configuredOptions = new();
        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            configuredOptions,
            endpointOptions,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com"
            });

        ServiceProvider services = CreateSdkServices(configuredOptions);

        try
        {
            DefaultHttpContext metadataContext = CreateContext(services, HttpMethods.Get, "/.well-known/oauth-protected-resource/mcp");
            IAuthenticationRequestHandler metadataHandler = await GetMcpHandlerAsync(services, metadataContext);
            Assert.True(await metadataHandler.HandleRequestAsync());

            metadataContext.Response.Body.Position = 0;
            using JsonDocument metadata = await JsonDocument.ParseAsync(
                metadataContext.Response.Body,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(
                "https://mcp.contoso.com/mcp/",
                metadata.RootElement.GetProperty("resource").GetString());
            Assert.Equal(
                "https://login.contoso.com/tenant/v2.0",
                metadata.RootElement.GetProperty("authorization_servers")[0].GetString());
            Assert.Equal(
                "https://mcp.contoso.com/mcp/Mcp.Tools.ReadWrite",
                metadata.RootElement.GetProperty("scopes_supported")[0].GetString());

            DefaultHttpContext challengeContext = CreateContext(services, HttpMethods.Post, "/mcp");
            IAuthenticationHandler challengeHandler = await GetMcpHandlerAsync(services, challengeContext);
            await challengeHandler.ChallengeAsync(new AuthenticationProperties());

            Assert.Equal(StatusCodes.Status401Unauthorized, challengeContext.Response.StatusCode);
            Assert.Contains(
                "https://mcp.contoso.com/.well-known/oauth-protected-resource/mcp",
                challengeContext.Response.Headers.WWWAuthenticate.ToString(),
                StringComparison.Ordinal);
        }
        finally
        {
            await services.DisposeAsync();
        }
    }

    [Fact]
    public async Task SdkHandler_DerivesDefaultResourceAndRootChallenge()
    {
        McpHttpEndpointOptions endpointOptions = CreateOptions();
        McpAuthenticationOptions configuredOptions = new();
        OAuthProtectedResourceMetadataHelper.ConfigureAuthenticationOptions(
            configuredOptions,
            endpointOptions,
            new MicrosoftIdentityApplicationOptions
            {
                ClientId = "client-id",
                TenantId = "tenant-id",
                Instance = "https://login.microsoftonline.com"
            });
        ServiceProvider services = CreateSdkServices(configuredOptions);

        try
        {
            DefaultHttpContext metadataContext = CreateContext(services, HttpMethods.Get, "/.well-known/oauth-protected-resource");
            IAuthenticationRequestHandler metadataHandler = await GetMcpHandlerAsync(services, metadataContext);
            Assert.True(await metadataHandler.HandleRequestAsync());

            metadataContext.Response.Body.Position = 0;
            using JsonDocument metadata = await JsonDocument.ParseAsync(
                metadataContext.Response.Body,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("https://mcp.contoso.com", metadata.RootElement.GetProperty("resource").GetString());
            Assert.Equal(
                "https://login.microsoftonline.com/tenant-id/v2.0",
                metadata.RootElement.GetProperty("authorization_servers")[0].GetString());
            Assert.Equal(
                "client-id/Mcp.Tools.ReadWrite",
                metadata.RootElement.GetProperty("scopes_supported")[0].GetString());

            DefaultHttpContext challengeContext = CreateContext(services, HttpMethods.Post, "/");
            IAuthenticationHandler challengeHandler = await GetMcpHandlerAsync(services, challengeContext);
            await challengeHandler.ChallengeAsync(new AuthenticationProperties());

            Assert.Contains(
                "https://mcp.contoso.com/.well-known/oauth-protected-resource",
                challengeContext.Response.Headers.WWWAuthenticate.ToString(),
                StringComparison.Ordinal);
        }
        finally
        {
            await services.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("McpServer:Resource", "/mcp")]
    [InlineData("McpServer:Resource", "http://mcp.contoso.com/mcp")]
    [InlineData("McpServer:Resource", "https://mcp.contoso.com/mcp#fragment")]
    [InlineData("McpServer:Resource", "https://mcp.contoso.com/mcp?x=1")]
    [InlineData("McpServer:Resource", "https://mcp.contoso.com/.well-known/mcp")]
    [InlineData("McpServer:Resource", "https://mcp.contoso.com/health")]
    [InlineData("McpServer:Resource", "https://mcp.contoso.com/a/../mcp")]
    [InlineData("McpServer:AuthorizationServers:0", "http://login.contoso.com/tenant/v2.0")]
    public void InvalidSettings_Throw(string key, string value)
    {
        Assert.Throws<InvalidOperationException>(() => CreateOptions((key, value)));
    }

    [Theory]
    [InlineData("http://localhost:5001/mcp")]
    [InlineData("http://127.0.0.1:5001/mcp")]
    public void LoopbackHttpResource_IsAllowed(string resource)
    {
        McpHttpEndpointOptions options = CreateOptions(("McpServer:Resource", resource));

        Assert.Equal(resource, options.Resource);
    }

    private static DefaultHttpContext CreateContext(
        IServiceProvider services,
        string method,
        string path,
        string scheme = "https",
        string? forwardedProto = null)
    {
        DefaultHttpContext context = new()
        {
            RequestServices = services
        };
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString("mcp.contoso.com");
        if (forwardedProto is not null)
        {
            context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        }

        context.Response.Body = new MemoryStream();
        return context;
    }

    private static ServiceProvider CreateSdkServices(McpAuthenticationOptions options) =>
        new ServiceCollection()
            .AddLogging()
            .AddAuthentication(authenticationOptions =>
            {
                authenticationOptions.DefaultAuthenticateScheme = McpAuthenticationDefaults.AuthenticationScheme;
                authenticationOptions.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddMcp(authenticationOptions =>
            {
                authenticationOptions.ResourceMetadata = options.ResourceMetadata;
                authenticationOptions.ResourceMetadataUri = options.ResourceMetadataUri;
                authenticationOptions.Events = options.Events;
            })
            .Services
            .BuildServiceProvider();

    private static async Task<IAuthenticationRequestHandler> GetMcpHandlerAsync(
        IServiceProvider services,
        DefaultHttpContext context)
    {
        IAuthenticationSchemeProvider schemeProvider = services.GetRequiredService<IAuthenticationSchemeProvider>();
        AuthenticationScheme scheme = Assert.IsType<AuthenticationScheme>(
            await schemeProvider.GetSchemeAsync(McpAuthenticationDefaults.AuthenticationScheme));
        IAuthenticationHandler handler = Assert.IsAssignableFrom<IAuthenticationHandler>(
            await services.GetRequiredService<IAuthenticationHandlerProvider>().GetHandlerAsync(context, scheme.Name));
        await handler.InitializeAsync(scheme, context);
        return Assert.IsAssignableFrom<IAuthenticationRequestHandler>(handler);
    }
}
