// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Identity.Web;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Services.Azure.Authentication;

public sealed class HttpOnBehalfOfTokenCredentialProviderTests
{
    private const string ScopeUriClaim = "http://schemas.microsoft.com/identity/claims/scope";

    public static TheoryData<Claim[], bool> PrincipalClaims => new()
    {
        { [new("roles", "Mcp.Tools.ReadWrite.All")], true },
        { [new(ClaimTypes.Role, "Mcp.Tools.ReadWrite.All")], true },
        { [new("idtyp", "app"), new("roles", "Mcp.Tools.ReadWrite.All")], true },
        { [new("scp", "Mcp.Tools.ReadWrite")], false },
        { [new(ScopeUriClaim, "Mcp.Tools.ReadWrite")], false },
        { [new("idtyp", "user"), new("scp", "Mcp.Tools.ReadWrite")], false },
        { [new("sub", "user-object-id")], false },
    };

    [Theory]
    [MemberData(nameof(PrincipalClaims))]
    public void IsAppOnlyToken_ClassifiesPrincipal(Claim[] claims, bool expected)
    {
        Assert.Equal(expected, HttpOnBehalfOfTokenCredentialProvider.IsAppOnlyToken(CreatePrincipal(claims)));
    }

    [Fact]
    public async Task GetTokenCredentialAsync_AppOnlyToken_ThrowsBeforeOnBehalfOfExchange()
    {
        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal([new("roles", "Mcp.Tools.ReadWrite.All")])
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var provider = new HttpOnBehalfOfTokenCredentialProvider(accessor, NullLogger<HttpOnBehalfOfTokenCredentialProvider>.Instance);

        var ex = await Assert.ThrowsAsync<OnBehalfOfUserTokenRequiredException>(
            () => provider.GetTokenCredentialAsync(null, TestContext.Current.CancellationToken));

        Assert.Contains("UseHostingEnvironmentIdentity", ex.Message);
    }

    [Theory]
    [InlineData("tid")]
    [InlineData("http://schemas.microsoft.com/identity/claims/tenantid")]
    public async Task GetTokenCredentialAsync_MismatchedTenantClaim_ThrowsInvalidOperationException(string tenantClaimType)
    {
        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal(
            [
                new("scp", "Mcp.Tools.ReadWrite"),
                new(tenantClaimType, "11111111-1111-1111-1111-111111111111"),
            ])
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var provider = new HttpOnBehalfOfTokenCredentialProvider(accessor, NullLogger<HttpOnBehalfOfTokenCredentialProvider>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetTokenCredentialAsync("22222222-2222-2222-2222-222222222222", TestContext.Current.CancellationToken));

        Assert.Contains("does not match the tenant of the authenticated user", ex.Message);
    }

    [Fact]
    public async Task GetTokenCredentialAsync_MissingTenantClaim_ThrowsInvalidOperationException()
    {
        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal([new("scp", "Mcp.Tools.ReadWrite")])
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var provider = new HttpOnBehalfOfTokenCredentialProvider(accessor, NullLogger<HttpOnBehalfOfTokenCredentialProvider>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetTokenCredentialAsync("22222222-2222-2222-2222-222222222222", TestContext.Current.CancellationToken));

        Assert.Contains("does not have a tenant ID claim", ex.Message);
    }

    [Theory]
    [InlineData("tid", "11111111-1111-1111-1111-111111111111", "11111111-1111-1111-1111-111111111111")]
    [InlineData("http://schemas.microsoft.com/identity/claims/tenantid", "11111111-1111-1111-1111-111111111111", "11111111-1111-1111-1111-111111111111")]
    [InlineData("tid", "11111111-1111-1111-1111-111111111111", "11111111111111111111111111111111")]
    [InlineData("http://schemas.microsoft.com/identity/claims/tenantid", "11111111-1111-1111-1111-111111111111", "11111111111111111111111111111111")]
    public async Task GetTokenCredentialAsync_MatchingTenantClaim_ReturnsRequestScopedCredential(
        string tenantClaimType,
        string claimTenantId,
        string requestedTenantId)
    {
        var expectedCredential = (MicrosoftIdentityTokenCredential)RuntimeHelpers.GetUninitializedObject(typeof(MicrosoftIdentityTokenCredential));
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(MicrosoftIdentityTokenCredential)).Returns(expectedCredential);

        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal(
            [
                new("scp", "Mcp.Tools.ReadWrite"),
                new(tenantClaimType, claimTenantId),
            ]),
            RequestServices = serviceProvider,
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);
        var provider = new HttpOnBehalfOfTokenCredentialProvider(accessor, NullLogger<HttpOnBehalfOfTokenCredentialProvider>.Instance);

        var actual = await provider.GetTokenCredentialAsync(requestedTenantId, TestContext.Current.CancellationToken);

        Assert.Same(expectedCredential, actual);
    }

    private static ClaimsPrincipal CreatePrincipal(Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "Bearer"));
}
