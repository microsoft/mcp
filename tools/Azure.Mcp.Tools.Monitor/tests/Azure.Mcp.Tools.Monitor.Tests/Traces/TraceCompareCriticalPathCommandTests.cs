// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Monitor.Commands.Traces;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.Traces;

public sealed class TraceCompareCriticalPathCommandTests()
    : SubscriptionCommandUnitTestsBase<TraceCompareCriticalPathCommand, IMonitorTracesService>
{
    private const string Id = "0123456789abcdef0123456789abcdef";
    private const string Ids = $"--trace-ids {Id} --compare-trace-ids {Id}";
    private const string Target = "--subscription sub --resource-group rg --workspace amw --start-time 2026-01-02T00:00:00Z --end-time 2026-01-02T01:00:00Z";

    [Theory]
    [InlineData($"--trace-ids {Id} --compare-trace-ids {Id}", true)]
    [InlineData("--trace-ids 01234567-89ab-cdef-0123-456789abcdef --compare-trace-ids 01234567-89ab-cdef-0123-456789abcdef", true)]
    [InlineData($"--trace-ids {Id} --compare-query Traces", false)]
    [InlineData($"--trace-ids invalid --compare-trace-ids {Id}", false)]
    [InlineData($"--trace-ids {Id}", false)]
    [InlineData($"{Ids} --aggregate-by evil/field", false)]
    [InlineData($"{Ids} --aggregate-by \"span.name'] | project trace_id\"", false)]
    [InlineData($"{Ids} --aggregate-by \"span.attributes.key'] | project trace_id\"", false)]
    [InlineData($"{Ids} --aggregate-by span.attributes.key\\", false)]
    [InlineData($"{Ids} --percentiles 100", false)]
    [InlineData($"{Ids} --percentiles 0", false)]
    public async Task ValidatesIdsAndGrouping(string args, bool valid)
    {
        StubComparison();

        var response = await ExecuteCommandAsync($"{Target} {args}");
        Assert.Equal(valid ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (!valid)
        {
            Assert.Empty(Service.ReceivedCalls());
        }
        else
        {
            await Service.Received(1).ComparePopulationsAsync("sub", "rg", "amw", "critical-path",
                Arg.Is<TraceComparisonRequest>(r => r.Current.Options!.IncludeSamples == true
                    && r.Current.Options.ResolveTraceLinks == false && r.Current.Options.MaxResults == 10000
                && r.Current.Query == "Traces | summarize p50=percentile(duration_nano, 50), p95=percentile(duration_nano, 95), p99=percentile(duration_nano, 99) by ['span.name']"),
                Arg.Any<string?>(), Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task ExecuteAsync_NormalizesAndDeduplicatesGuidFormatsContainingCommas()
    {
        StubComparison();

        string id = Guid.Parse(Id).ToString("X");

        var response = await ExecuteCommandAsync($"{Target} --trace-ids \"{id}\" --trace-ids {Id.ToUpperInvariant()} --compare-trace-ids {Id}");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ComparePopulationsAsync("sub", "rg", "amw", "critical-path",
            Arg.Is<TraceComparisonRequest>(request => request.Current.TraceId == Id && request.CompareTo.TraceId == Id),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData($"{Ids} --exclude-subtree-prefixes \" \"", "Exclude subtree prefixes must not be empty or whitespace.")]
    [InlineData($"{Ids} --deprioritize-subtree-prefixes \" \"", "Deprioritize subtree prefixes must not be empty or whitespace.")]
    [InlineData($"{Ids} --exclude-subtree-prefixes sql. --deprioritize-subtree-prefixes sql.", "The exact same subtree prefix cannot appear in both prefix lists.")]
    public async Task RejectsInvalidSubtreePrefixCombinations(string args, string error)
    {
        var response = await ExecuteCommandAsync($"{Target} {args}");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains(error, response.Message, StringComparison.Ordinal);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10001, 10000)]
    [InlineData(100000, 10000)]
    public async Task ClampsMaxResultsToComparisonLimit(int requested, int expected)
    {
        StubComparison();

        var response = await ExecuteCommandAsync($"{Target} {Ids} --max-results {requested}");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ComparePopulationsAsync("sub", "rg", "amw", "critical-path",
            Arg.Is<TraceComparisonRequest>(request => request.Current.Options!.MaxResults == expected),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData($"--trace-ids {Id} --trace-ids fedcba9876543210fedcba9876543210 --compare-trace-ids {Id}")]
    [InlineData($"--trace-ids {Id} --compare-trace-ids {Id} --compare-trace-ids fedcba9876543210fedcba9876543210")]
    public async Task RejectsPopulationsAboveMaxResults(string ids)
    {
        var response = await ExecuteCommandAsync($"{Target} {ids} --max-results 1");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--max-results", response.Message, StringComparison.Ordinal);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task AcceptsMoreThanFiveValidPercentiles()
    {
        StubComparison();

        var response = await ExecuteCommandAsync(
            $"{Target} {Ids} --percentiles 1 2 3 4 5 6");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ComparePopulationsAsync("sub", "rg", "amw", "critical-path",
            Arg.Is<TraceComparisonRequest>(r => r.Current.Query == "Traces | summarize p1=percentile(duration_nano, 1), p2=percentile(duration_nano, 2), p3=percentile(duration_nano, 3), p4=percentile(duration_nano, 4), p5=percentile(duration_nano, 5), p6=percentile(duration_nano, 6) by ['span.name']"),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("['span.name'] span.service.name", "['span.name'], ['span.service.name']")]
    [InlineData("span.attributes.http.request.header.user-agent", "['span.attributes.http.request.header.user-agent']")]
    [InlineData("['span.attributes.http.request.header.user-agent']", "['span.attributes.http.request.header.user-agent']")]
    [InlineData("span.attributes.guid:x-request-id", "['span.attributes.guid:x-request-id']")]
    [InlineData("span.attributes.k8s.pod.label.app.kubernetes.io/name", "['span.attributes.k8s.pod.label.app.kubernetes.io/name']")]
    [InlineData("['span.attributes.k8s.pod.label.app.kubernetes.io/name']", "['span.attributes.k8s.pod.label.app.kubernetes.io/name']")]
    public async Task ExecuteAsync_NormalizesGroupingBeforeBuildingCustomPercentiles(string fields, string expected)
    {
        StubComparison();

        var response = await ExecuteCommandAsync(
            $"{Target} {Ids} --aggregate-by {fields} --percentiles 25 90");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ComparePopulationsAsync("sub", "rg", "amw", "critical-path",
            Arg.Is<TraceComparisonRequest>(r => r.Current.Query == $"Traces | summarize p25=percentile(duration_nano, 25), p90=percentile(duration_nano, 90) by {expected}"),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    private void StubComparison() =>
        Service.ComparePopulationsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<TraceComparisonRequest>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>()).Returns(new TraceQueryResult { Status = "Succeeded", OperationId = "operation" });
}
