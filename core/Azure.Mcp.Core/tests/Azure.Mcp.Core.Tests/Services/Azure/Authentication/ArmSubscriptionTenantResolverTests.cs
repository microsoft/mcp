// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Net.Http.Headers;
using Azure.ResourceManager;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Services.Azure.Authentication;

public class ArmSubscriptionTenantResolverTests
{
    private const string Subscription = "22222222-2222-2222-2222-222222222222";
    private const string Tenant = "33333333-3333-3333-3333-333333333333";

    [Fact]
    public async Task GetTenantIdAsync_ReadsTenantFromUnauthenticatedChallengeAndCaches()
    {
        var handler = new ChallengeHandler($"authorization_uri=\"https://login.windows.net/{Tenant}\", error=\"invalid_token\"");
        var resolver = CreateResolver(handler);

        Assert.Equal(Tenant, await resolver.GetTenantIdAsync(Subscription, TestContext.Current.CancellationToken));
        Assert.Equal(Tenant, await resolver.GetTenantIdAsync(Subscription.ToUpperInvariant(), TestContext.Current.CancellationToken));

        var request = Assert.Single(handler.Requests);
        Assert.Equal($"https://management.azure.com/subscriptions/{Subscription}?api-version=2022-12-01", request.RequestUri!.ToString());
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task GetTenantIdAsync_ReturnsNullWithoutChallenge()
    {
        var handler = new ChallengeHandler(null);
        var resolver = CreateResolver(handler);

        Assert.Null(await resolver.GetTenantIdAsync(Subscription, TestContext.Current.CancellationToken));
        Assert.Null(await resolver.GetTenantIdAsync(Subscription, TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetTenantIdAsync_DoesNotCallArmForNonGuidSubscription()
    {
        var handler = new ChallengeHandler(null);
        var resolver = CreateResolver(handler);

        Assert.Null(await resolver.GetTenantIdAsync("../../providers", TestContext.Current.CancellationToken));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("authorization_uri=\"https://login.microsoftonline.us/not-a-guid\"")]
    [InlineData("realm=\"\"")]
    public void ParseTenantId_ReturnsNullForUnexpectedChallenge(string parameter) =>
        Assert.Null(ArmSubscriptionTenantResolver.ParseTenantId([new AuthenticationHeaderValue("Bearer", parameter)]));

    private static ArmSubscriptionTenantResolver CreateResolver(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var cloud = Substitute.For<IAzureCloudConfiguration>();
        cloud.ArmEnvironment.Returns(ArmEnvironment.AzurePublicCloud);
        return new ArmSubscriptionTenantResolver(factory, cloud, NullLogger<ArmSubscriptionTenantResolver>.Instance);
    }

    private sealed class ChallengeHandler(string? challenge) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var response = new HttpResponseMessage(challenge is null ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized);
            if (challenge is not null)
            {
                response.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer", challenge));
            }
            return Task.FromResult(response);
        }
    }
}
