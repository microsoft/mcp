// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.Traces;

public sealed class TraceComparisonServiceTests()
{
    private const string Id = "0123456789abcdef0123456789abcdef";
    private const string ComparisonId = "fedcba9876543210fedcba9876543210";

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
            analysis, request,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal($"/traces:compare-{analysis}", handler.LastSubmitUri!.AbsolutePath);
        Assert.Contains("api-version=2026-01-10-preview", handler.LastSubmitUri.Query);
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
