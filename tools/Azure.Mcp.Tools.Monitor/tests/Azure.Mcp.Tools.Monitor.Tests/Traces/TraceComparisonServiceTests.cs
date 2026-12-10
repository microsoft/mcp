// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Microsoft.Mcp.Core.Services.Time;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.Traces;

public sealed class TraceComparisonServiceTests()
{
    private const string Id = "0123456789abcdef0123456789abcdef";
    private const string ComparisonId = "fedcba9876543210fedcba9876543210";

    [Fact]
    public async Task CriticalPath_RefreshesExpiredDataPlaneToken()
    {
        using var handler = new MonitorTracesTestHandler(1, false);
        var (service, azureService) = MonitorTracesServiceTests.CreateService(handler);
        TokenCredential credential = await azureService.GetTokenCredentialAsync(null, TestContext.Current.CancellationToken);
        credential.GetTokenAsync(
            Arg.Is<TokenRequestContext>(context => context.Scopes.Contains(MonitorTracesService.TraceDataPlaneScope)),
            Arg.Any<CancellationToken>()).Returns(
            new AccessToken("expired-token", DateTimeOffset.UtcNow.AddSeconds(-1)),
            new AccessToken("fresh-token", DateTimeOffset.UtcNow.AddHours(1)));

        await service.ComparePopulationsAsync(MonitorTracesTestHandler.Subscription, "rg", "amw0",
            "critical-path", Request(true), "Traces | summarize count=count() by ['span.name']",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Bearer fresh-token", handler.DataPlaneAuthorizationHeaders[^1]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Comparison_ReportsAnInFlightPollTimeoutAsUncertain(int stalledPoll)
    {
        using var first = Page("""{"value":[{"id":"first"}],"nextLink":"more"}""");
        using var handler = new MonitorTracesTestHandler(1, false, resultPages: [first], stallPollOnCall: stalledPoll);
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        DateTime now = DateTime.UtcNow;
        clock.UtcNow.Returns(now, now.AddSeconds(179.5));
        var (service, _) = MonitorTracesServiceTests.CreateService(handler, clock);

        var error = await Assert.ThrowsAsync<TraceQueryException>(() => service.ComparePopulationsAsync(
            MonitorTracesTestHandler.Subscription, "rg", "amw0", "statistics", Request(false),
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.GatewayTimeout, error.StatusCode);
        Assert.Equal("Failed", error.PartialResult.Status);
        Assert.Contains("uncertain", error.Message, StringComparison.Ordinal);
        if (stalledPoll == 1)
        {
            Assert.Null(error.PartialResult.Payload);
        }
        else
        {
            Assert.Equal("first", error.PartialResult.Payload!.Value.GetProperty("value")[0].GetProperty("id").GetString());
        }
    }

    [Fact]
    public async Task Comparison_ReportsFirstPageHttpClientTimeoutAsUncertain()
    {
        using var handler = new MonitorTracesTestHandler(1, false, stallPollOnCall: 1);
        var (service, azureService) = MonitorTracesServiceTests.CreateService(handler);
        azureService.GetClient(Arg.Any<string?>()).Returns(_ =>
            new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromMilliseconds(100) });

        var error = await Assert.ThrowsAsync<TraceQueryException>(() => service.ComparePopulationsAsync(
            MonitorTracesTestHandler.Subscription, "rg", "amw0", "statistics", Request(false),
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.GatewayTimeout, error.StatusCode);
        Assert.Equal("op-1234", error.PartialResult.OperationId);
        Assert.Null(error.PartialResult.Payload);
        Assert.Contains("Restart", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, handler.PollCalls);
    }

    [Fact]
    public async Task Comparison_RemainsResumableWhenPollDelayTimesOut()
    {
        using var pending = new HttpResponseMessage(HttpStatusCode.Accepted);
        using var handler = new MonitorTracesTestHandler(1, false, resultPages: [pending]);
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        DateTime now = DateTime.UtcNow;
        clock.UtcNow.Returns(now, now.AddSeconds(179.5), now.AddSeconds(179));
        var (service, _) = MonitorTracesServiceTests.CreateService(handler, clock);

        var result = await service.ComparePopulationsAsync(
            MonitorTracesTestHandler.Subscription, "rg", "amw0", "statistics", Request(false),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Running", result.Status);
        Assert.Equal("op-1234", result.OperationId);
        Assert.Equal(1, handler.PollCalls);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("  ", "empty")]
    [InlineData("{", "malformed JSON")]
    [InlineData("[]", "operationId")]
    [InlineData("null", "operationId")]
    [InlineData("{}", "operationId")]
    [InlineData("""{"operationId":42}""", "operationId")]
    [InlineData("""{"operationId":" "}""", "operationId")]
    public async Task Submissions_RejectInvalidResponseBeforePolling(string body, string message)
    {
        foreach (bool comparison in new[] { false, true })
        {
            using var handler = new MonitorTracesTestHandler(1, false, submitBody: body);
            var (service, _) = MonitorTracesServiceTests.CreateService(handler);
            var exception = await Assert.ThrowsAsync<HttpRequestException>(() => comparison
                ? service.ComparePopulationsAsync(
                    MonitorTracesTestHandler.Subscription, "rg", "amw0", "statistics", Request(false),
                    cancellationToken: TestContext.Current.CancellationToken)
                : service.RunQueryAsync(
                    MonitorTracesTestHandler.Subscription, "rg", "amw0", "Traces",
                    DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow, 10, false,
                    cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal(HttpStatusCode.BadGateway, exception.StatusCode);
            Assert.Contains(message, exception.Message, StringComparison.Ordinal);
            Assert.Equal(1, handler.SubmitCalls);
            Assert.Equal(0, handler.PollCalls);
        }
    }

    [Theory]
    [InlineData("statistics")]
    [InlineData("attributes")]
    [InlineData("critical-path")]
    public async Task Comparison_UsesDedicatedEnvelopeAndPreservesAllJoinedRows(string analysis)
    {
        using var first = Page("""{"value":[{"current":{"count":5},"compareTo":null,"status":"currentOnly"}],"nextLink":"ignored","isPartialResult":true,"totalTraces":452}""");
        using var second = Page("""{"value":[{"current":null,"compareTo":{"count":450},"status":"compareToOnly"}],"isPartialResult":false}""");
        using var handler = new MonitorTracesTestHandler(1, false, resultPages: [first, second]);
        var (service, _) = MonitorTracesServiceTests.CreateService(handler);
        var request = Request(analysis == "critical-path");
        request.Current.Options = new() { MaxResults = 1 };

        var result = await service.ComparePopulationsAsync(MonitorTracesTestHandler.Subscription, "rg", "amw0",
            analysis, request, "Traces | summarize p99=percentile(duration_nano, 99) by ['span.name']",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal($"/traces:compare-{analysis}", handler.SubmitUris.Single().AbsolutePath);
        Assert.Contains("api-version=2026-01-10-preview", handler.SubmitUris[0].Query);
        using var body = JsonDocument.Parse(handler.LastSubmitBody!);
        var current = body.RootElement.GetProperty("current");
        var comparison = body.RootElement.GetProperty("compareTo");
        Assert.Equal(MonitorTracesTestHandler.TraceAccount, body.RootElement.GetProperty("traceAccountId").GetString());
        Assert.Equal("KQL", current.GetProperty("language").GetString());
        Assert.False(current.TryGetProperty("traceAccountId", out _));
        Assert.Equal(1, current.GetProperty("options").GetProperty("maxResults").GetInt32());
        Assert.Equal("2026-01-02T00:00:00Z", current.GetProperty("timeRange").GetProperty("startTime").GetString());
        Assert.Equal("2026-01-01T00:00:00Z", comparison.GetProperty("timeRange").GetProperty("startTime").GetString());
        if (analysis == "critical-path")
        {
            Assert.Equal(Id, current.GetProperty("traceId").GetString());
            Assert.Equal(ComparisonId, comparison.GetProperty("traceId").GetString());
            Assert.False(comparison.TryGetProperty("query", out _));
        }
        else
        {
            Assert.Equal("Traces | where error_rate > 0", comparison.GetProperty("query").GetString());
        }
        Assert.Equal("Succeeded", result.Status);
        Assert.Equal(2, result.Payload!.Value.GetProperty("value").GetArrayLength());
        Assert.True(result.Payload.Value.GetProperty("isPartialResult").GetBoolean());
        Assert.Equal(452, result.Payload.Value.GetProperty("totalTraces").GetInt32());
        Assert.False(result.OutputLimitReached);

        await service.ResumeQueryAsync(MonitorTracesTestHandler.Subscription, "rg", "amw0", result.OperationId!,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, handler.SubmitCalls);
    }

    [Theory]
    [InlineData("statistics")]
    [InlineData("attributes")]
    public async Task Comparison_OmitsInheritedQueryAndWindow(string analysis)
    {
        using var handler = new MonitorTracesTestHandler(1, false);
        var (service, _) = MonitorTracesServiceTests.CreateService(handler);
        var request = Request(false);
        request.CompareTo = new() { Query = "Traces" };
        await service.ComparePopulationsAsync(MonitorTracesTestHandler.Subscription, "rg", "amw0",
            analysis, request, cancellationToken: TestContext.Current.CancellationToken);
        using var body = JsonDocument.Parse(handler.LastSubmitBody!);
        Assert.False(body.RootElement.GetProperty("compareTo").TryGetProperty("timeRange", out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(101)]
    public async Task Comparison_RejectsInvalidAccountIdBeforeDataPlaneSubmit(int length)
    {
        using var handler = new MonitorTracesTestHandler(1, false,
            accountId: new string(length == 1 ? ' ' : 'a', length));
        var (service, _) = MonitorTracesServiceTests.CreateService(handler);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ComparePopulationsAsync(
            MonitorTracesTestHandler.Subscription, "rg", "amw0", "statistics", Request(false),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, handler.DataPlaneCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CriticalPath_RejectsPopulationsAboveRequestedLimit(bool compareTo)
    {
        using var handler = new MonitorTracesTestHandler(1, false);
        var (service, _) = MonitorTracesServiceTests.CreateService(handler);
        var request = Request(true);
        request.Current.Options = new() { MaxResults = 1 };
        (compareTo ? request.CompareTo : request.Current).TraceId = $"{Id},{ComparisonId}";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ComparePopulationsAsync(
            MonitorTracesTestHandler.Subscription, "rg", "amw0", "critical-path", request, "Traces",
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("--max-results", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.SubmitCalls);
    }

    private static HttpResponseMessage Page(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static TraceComparisonRequest Request(bool criticalPath) => new()
    {
        Current = new()
        {
            Query = criticalPath ? null : "Traces",
            Language = "KQL",
            TraceId = criticalPath ? Id : null,
            TimeRange = new() { StartTime = "2026-01-02T00:00:00Z", EndTime = "2026-01-02T01:00:00Z" },
            Options = new() { MaxResults = 10000 },
        },
        CompareTo = new()
        {
            Query = criticalPath ? null : "Traces | where error_rate > 0",
            TraceId = criticalPath ? ComparisonId : null,
            TimeRange = new() { StartTime = "2026-01-01T00:00:00Z", EndTime = "2026-01-01T01:00:00Z" },
        },
    };
}
