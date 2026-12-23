// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.IoTHub.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.IoTHub.Tests.Services;

public sealed class IoTHubQueryPaginationServiceTests
{
    [Fact]
    public async Task RunQuery_ExchangesTheUnmodifiedContinuationHeader()
    {
        const string marker = "opaque+/=&next=value";
        const string query = "SELECT deviceId FROM devices";
        int requests = 0;
        using var handler = new RoutingDiagnosticsHttpMessageHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/devices/query", request.RequestUri?.AbsolutePath);
            Assert.Equal("2", Assert.Single(request.Headers.GetValues("x-ms-max-item-count")));
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            if (requests++ == 0)
            {
                Assert.False(request.Headers.Contains("x-ms-continuation"));
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };
                response.Headers.Add("x-ms-continuation", marker);
                return response;
            }

            Assert.Equal(marker, Assert.Single(request.Headers.GetValues("x-ms-continuation")));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""[{"deviceId":"device1"}]"""),
            };
        });
        var clientFactory = Substitute.For<IHttpClientFactory>();
        clientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var hostnameResolver = Substitute.For<IIoTHubHostnameResolver>();
        hostnameResolver.GetHostnameAsync("hub", "rg", "sub", null, Arg.Any<CancellationToken>())
            .Returns("hub.azure-devices.net");
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        azureService.GetTokenCredentialAsync(null, Arg.Any<CancellationToken>()).Returns(credential);
        var service = new IoTHubDeviceService(hostnameResolver, clientFactory, azureService,
            NullLogger<IoTHubDeviceService>.Instance);
        var cancellationToken = TestContext.Current.CancellationToken;

        var first = await service.RunQuery(query, "hub", "rg", "sub", 2, cancellationToken: cancellationToken);
        Assert.Empty(first.Items);
        Assert.Equal(marker, first.ContinuationToken);
        Assert.Equal(1, requests);

        var last = await service.RunQuery(query, "hub", "rg", "sub", 2, first.ContinuationToken,
            cancellationToken: cancellationToken);
        Assert.Single(last.Items);
        Assert.Null(last.ContinuationToken);
        Assert.Equal(2, requests);
        await credential.Received(2).GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>());
    }
}
