// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Tools.Optimization.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Helpers;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Optimization.Tests.Services;

public sealed class OptimizationMonitorClientTests
{
    private const string ResourceIdPrefix = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm-";

    [Theory]
    [InlineData("a'b", @"a\'b")]
    [InlineData(@"a\b", @"a\\b")]
    [InlineData(@"a\'b", @"a\\\'b")]
    [InlineData(@"test\", @"test\\")]
    public static async Task GetUtilizationAsync_EscapesResourceIdInMemoryLogsKqlQuery(string suffix, string expectedEscapedSuffix)
    {
        var resourceId = ResourceIdPrefix + suffix;
        var expectedEscaped = ResourceIdPrefix + expectedEscapedSuffix;
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        using var handler = new StubHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var client = new OptimizationMonitorClient(
            httpClient,
            credential,
            "https://management.azure.com",
            "https://management.azure.com/.default",
            NullLogger.Instance);
        var endTime = new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.Zero);
        var startTime = endTime.AddHours(-6);

        await client.GetUtilizationAsync(
            resourceId,
            startTime,
            endTime,
            TimeSpan.FromHours(6),
            TestContext.Current.CancellationToken);

        Assert.NotNull(handler.CapturedLogsQuery);
        Assert.Contains(
            $"| where _ResourceId =~ '{expectedEscaped}'",
            handler.CapturedLogsQuery.Split('\n').Select(line => line.Trim()),
            StringComparer.Ordinal);
        Assert.Equal(handler.CapturedLogsQuery, KqlSanitizer.SanitizeStringLiterals(handler.CapturedLogsQuery));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        public string? CapturedLogsQuery { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post)
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                using var document = JsonDocument.Parse(body);
                CapturedLogsQuery = document.RootElement.GetProperty("query").GetString();
                return CreateJsonResponse("""{"tables":[]}""");
            }

            return CreateJsonResponse("""{"value":[]}""");
        }

        private static HttpResponseMessage CreateJsonResponse(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }
}
