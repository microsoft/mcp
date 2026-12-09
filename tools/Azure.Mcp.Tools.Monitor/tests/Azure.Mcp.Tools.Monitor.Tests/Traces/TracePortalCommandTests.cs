// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.Traces;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.Traces;

public sealed class TracePortalCommandTests
{
    private const string ResourceId = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/rg/providers/Microsoft.Monitor/accounts/amw";
    private const string Start = "2026-01-01T00:00:00.1234567Z";
    private const string End = "2026-01-01T01:00:00.1234567Z";
    private const string TraceId = "1234567890abcdef1234567890abcdef";
    private const string Label = "api/\u652f\u4ed8 &?# +%~";

    [Theory]
    [InlineData("500.000", "500", "ms")]
    [InlineData("500.125", "500125000", "ns")]
    [InlineData("0.0000019", "1", "ns")]
    [InlineData("0.0000009", "0", "ns")]
    [InlineData("9223372036854", "9223372036854", "ms")]
    public async Task Explorer_PreservesTraceWindowAndDuration(string duration, string display, string unit)
    {
        var result = ReadResult(await ExecuteAsync(Explorer(), "--end-time", End, "--min-duration-ms", duration));
        var parameters = Decode(result.Url, "Microsoft_Azure_WorkbooksExtension", "TraceExplorer.ReactView");
        Assert.Equal(ResourceId, parameters["resourceId"].GetString());
        var state = parameters["state"];
        Assert.Equal(ResourceId, state.GetProperty("traceAccountId").GetString());
        var traces = state.GetProperty("traces");
        var traceFilters = traces.GetProperty("traceFilter").GetProperty("value");
        Assert.Equal("StartTime", traceFilters[0].GetProperty("field").GetString());
        Assert.Equal(Start, traceFilters[0].GetProperty("values")[0].GetString());
        Assert.Equal(End, traceFilters[0].GetProperty("values")[1].GetString());
        Assert.Equal("Gt", traceFilters[1].GetProperty("operator").GetString());
        Assert.Equal(new[] { display, "", unit }, traceFilters[1].GetProperty("values").EnumerateArray().Select(static v => v.GetString()));
        Assert.Equal("explorer", result.View);
    }

    [Fact]
    public async Task Explorer_PreservesCustomFieldNamesInOneSpanGroup()
    {
        const string filters = """[{"field":"custom.Checkout/\u652f &?#","operator":"Equals","values":["api/\u652f\u4ed8 &?# +%~"]},{"field":"status.code","operator":"NotEquals","values":["Error"]}]""";
        var result = ReadResult(await ExecuteAsync(Explorer(), "--end-time", End, "--span-filters", filters));
        var traces = Decode(result.Url, "Microsoft_Azure_WorkbooksExtension", "TraceExplorer.ReactView")["state"].GetProperty("traces");
        var group = Assert.Single(traces.GetProperty("spanFilters").EnumerateArray());
        Assert.True(group.GetProperty("include").GetBoolean());
        Assert.True(group.GetProperty("direct").GetBoolean());
        var spans = group.GetProperty("value");
        Assert.Equal(2, spans.GetArrayLength());
        Assert.Equal("custom.Checkout/\u652f &?#", spans[0].GetProperty("field").GetString());
        Assert.Equal("Equals", spans[0].GetProperty("operator").GetString());
        Assert.Equal(Label, spans[0].GetProperty("values")[0].GetString());
        Assert.Equal("status.code", spans[1].GetProperty("field").GetString());
        Assert.Equal("NotEquals", spans[1].GetProperty("operator").GetString());
        Assert.Equal("Error", spans[1].GetProperty("values")[0].GetString());
        Assert.Contains("not chosen-root", result.ScopeNotice);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[]")]
    public async Task Explorer_EmptyFiltersDoNotInventPredicates(string? filters)
    {
        string[] extra = filters is null ? [] : ["--span-filters", filters];
        var result = ReadResult(await ExecuteAsync(Explorer(), ["--end-time", End, .. extra]));
        var traces = Decode(result.Url, "Microsoft_Azure_WorkbooksExtension", "TraceExplorer.ReactView")["state"].GetProperty("traces");
        Assert.Empty(traces.GetProperty("spanFilters").EnumerateArray());
        Assert.Single(traces.GetProperty("traceFilter").GetProperty("value").EnumerateArray());
    }

    [Theory]
    [InlineData("[")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("""[{"field":" ","operator":"Equals","values":["value"]}]""")]
    [InlineData("""[{"field":"private.attribute","operator":"Unsupported","values":["value"]}]""")]
    [InlineData("""[{"field":"custom.key","operator":"Equals","values":[null]}]""")]
    [InlineData("""[{"field":"custom.key","operator":"NotEquals","values":["a","b"]}]""")]
    [InlineData("""[{"field":"custom.key","operator":"Equals","values":["a"],"unexpected":true}]""")]
    [InlineData("""[{"field":"private.attribute","field":"custom.key","operator":"Equals","values":["a"]}]""")]
    public async Task Explorer_RejectsMalformedSpanFilters(string filters)
    {
        var response = await ExecuteAsync(Explorer(), "--end-time", End, "--span-filters", filters);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--span-filters", response.Message);
        Assert.DoesNotContain("private.attribute", response.TelemetryFailureMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("event/+#?%")]
    public async Task Details_PreservesObservedIdentityAndOptionalEvent(string? eventId)
    {
        string[] extra = eventId is null ? [] : ["--event-id", eventId];
        var result = ReadResult(await ExecuteAsync(Details(), ["--trace-id", TraceId, .. extra]));
        var parameters = Decode(result.Url, "AppInsightsExtension", "DetailsV2Blade");
        var component = parameters["ComponentId"];
        Assert.Equal(ResourceId, component.GetProperty("ResourceId").GetString());
        Assert.Equal("00000000-0000-0000-0000-000000000001", component.GetProperty("SubscriptionId").GetString());
        Assert.Equal("rg", component.GetProperty("ResourceGroup").GetString());
        Assert.Equal("amw", component.GetProperty("Name").GetString());
        Assert.Equal("microsoft.monitor/accounts", component.GetProperty("ResourceType").GetString());
        Assert.True(component.GetProperty("IsAzureFirst").GetBoolean());
        var model = parameters["DataModel"];
        Assert.Equal(TraceId, model.GetProperty("operationId").GetString());
        Assert.Equal(DateTimeOffset.Parse(Start), model.GetProperty("timestamp").GetDateTimeOffset());
        Assert.Equal(eventId is not null, model.TryGetProperty("eventId", out var selected));
        if (eventId is not null)
        {
            Assert.Equal(eventId, selected.GetString());
        }
        Assert.Equal("details", result.View);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Metrics_UsesStringQueryParamsAndExactMetricLabels(bool filtered)
    {
        string[] extra = filtered ? ["--service", Label, "--operation", "Checkout", "--status", "error"] : [];
        var result = ReadResult(await ExecuteAsync(Metrics(), ["--end-time", End, .. extra]));
        var parameters = Decode(result.Url, "Microsoft_Azure_Monitoring", "AzureGrafana.ReactView");
        Assert.Equal(ResourceId, parameters["ResourceId"].GetString());
        Assert.Equal("microsoft.monitor/accounts", parameters["GalleryType"].GetString());
        Assert.Equal("MonitorTraceMetricsREDServiceHealth", parameters["ConfigurationId"].GetString());
        Assert.Equal(JsonValueKind.String, parameters["QueryParams"].ValueKind);
        using var query = JsonDocument.Parse(parameters["QueryParams"].GetString()!);
        var root = query.RootElement;
        Assert.Equal("00000000-0000-0000-0000-000000000001", root.GetProperty("var-sub").GetString());
        Assert.Equal("rg", root.GetProperty("var-rg").GetString());
        Assert.Equal("Microsoft.Monitor/accounts", root.GetProperty("var-ns").GetString());
        Assert.Equal("amw", root.GetProperty("var-res").GetString());
        Assert.Equal(filtered ? Label : "$__all", root.GetProperty("var-service").GetString());
        Assert.Equal(filtered ? "Checkout" : "$__all", root.GetProperty("var-operation").GetString());
        Assert.Equal(filtered ? "error" : "$__all", root.GetProperty("var-status").GetString());
        Assert.Equal("2026-01-01T00:00:00.123Z", root.GetProperty("from").GetString());
        Assert.Equal("2026-01-01T01:00:00.123Z", root.GetProperty("to").GetString());
        Assert.Equal("metrics", result.View);
    }

    [Theory]
    [InlineData("guid")]
    [InlineData(ResourceId + "/traceContainers/default")]
    [InlineData(ResourceId + "?x=y")]
    [InlineData(ResourceId + "#x")]
    [InlineData("/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/amw")]
    public async Task AllViews_RejectInvalidResource(string resourceId)
    {
        var response = await ExecuteAsync(Explorer(), resourceId, Start, ["--end-time", End]);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--resource-id", response.TelemetryFailureMessage);
        Assert.DoesNotContain(resourceId, response.TelemetryFailureMessage);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Details(), resourceId, Start, ["--trace-id", TraceId])).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics(), resourceId, Start, ["--end-time", End])).Status);
    }

    [Theory]
    [InlineData("2026-01-01")]
    [InlineData("2026-01-01T00:00:00")]
    [InlineData("2026-01-01T00:00:00.Z")]
    [InlineData("2026-01-01T00:00:00.+00:00")]
    [InlineData("2026-02-30T00:00:00Z")]
    [InlineData("2026-01-01T00:00:00+02:00")]
    public async Task AllViews_RequireExplicitUtc(string time)
    {
        var response = await ExecuteAsync(Explorer(), ResourceId, time, ["--end-time", End]);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--start-time", response.TelemetryFailureMessage);
        Assert.DoesNotContain(time, response.TelemetryFailureMessage);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Details(), ResourceId, time, ["--trace-id", TraceId])).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics(), ResourceId, time, ["--end-time", End])).Status);
    }

    [Theory]
    [InlineData("--end-time", Start)]
    [InlineData("--end-time", "2025-01-01T00:00:00Z")]
    [InlineData("--end-time", "invalid")]
    [InlineData("--min-duration-ms", "-1")]
    [InlineData("--min-duration-ms", "9223372036854.000001")]
    public async Task Explorer_RejectsInvalidWindowOrFilter(string option, string value)
    {
        string[] extra = option == "--end-time" ? [] : ["--end-time", End];
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Explorer(), [.. extra, option, value])).Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad/id")]
    [InlineData("00000000000000000000000000000000")]
    [InlineData("gggggggggggggggggggggggggggggggg")]
    public async Task Details_RejectsInvalidTraceId(string traceId) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Details(), "--trace-id", traceId)).Status);

    [Theory]
    [InlineData("--service")]
    [InlineData("--operation")]
    public async Task Metrics_RejectsReservedAllLabelsValue(string option) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics(), "--end-time", End, option, "$__all")).Status);

    [Fact]
    public async Task ViewSchemas_RequireTheirOwnInputsAndRejectUnrelatedOptions()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Explorer())).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Details())).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics())).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Details(), "--trace-id", TraceId, "--event-id", " ")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics(), "--end-time", End, "--status", "Error")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExecuteAsync(Metrics(), ResourceId,
            "2026-01-01T00:00:00.0000001Z", ["--end-time", "2026-01-01T00:00:00.0000002Z"])).Status);
        AssertRejects(Details(), ["--trace-id", TraceId], "--end-time", End);
        AssertRejects(Explorer(), ["--end-time", End], "--trace-id", TraceId);
        AssertRejects(Metrics(), ["--end-time", End], "--span-filters", "[]");
    }

    private static void AssertRejects(IBaseCommand command, string[] validArgs, string option, string value)
    {
        string[] baseArgs = ["--resource-id", ResourceId, "--start-time", Start, .. validArgs];
        Assert.Empty(command.GetCommand().Parse(baseArgs).Errors);
        Assert.Contains(command.GetCommand().Parse([.. baseArgs, option, value]).Errors, e => e.Message.Contains(option));
    }

    [Fact]
    public async Task OversizedLink_FailsExplicitly()
    {
        var filters = $$"""[{"field":"custom.key","operator":"Equals","values":["{{new string('x', 1_000_000)}}"]}]""";
        var response = await ExecuteAsync(Explorer(), "--end-time", End, "--span-filters", filters);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("PortalFx URL length limit", response.Message);
    }

    [Fact]
    public void Commands_ResolveWithoutAzureServicesAndExposeStructuredResults()
    {
        var services = new ServiceCollection().AddLogging();
        new MonitorSetup().ConfigureServices(services);
        using var provider = services.BuildServiceProvider();
        IBaseCommand[] commands =
        [
            provider.GetRequiredService<TracePortalExplorerGetCommand>(),
            provider.GetRequiredService<TracePortalDetailsGetCommand>(),
            provider.GetRequiredService<TracePortalMetricsGetCommand>(),
        ];
        Assert.All(commands, command => Assert.Same(MonitorJsonContext.Default.TracePortalLinkResult, command.ResultTypeInfo));
    }

    private static TracePortalExplorerGetCommand Explorer() => new(NullLogger<TracePortalExplorerGetCommand>.Instance);
    private static TracePortalDetailsGetCommand Details() => new(NullLogger<TracePortalDetailsGetCommand>.Instance);
    private static TracePortalMetricsGetCommand Metrics() => new(NullLogger<TracePortalMetricsGetCommand>.Instance);

    private static Task<CommandResponse> ExecuteAsync(IBaseCommand command, params string[] extra) =>
        ExecuteAsync(command, ResourceId, Start, extra);

    private static Task<CommandResponse> ExecuteAsync(IBaseCommand command, string resourceId, string start, string[] extra) =>
        command.ExecuteAsync(new(), command.GetCommand().Parse(["--resource-id", resourceId, "--start-time", start, .. extra]),
            TestContext.Current.CancellationToken);

    private static TracePortalLinkResult ReadResult(CommandResponse response)
    {
        Assert.Equal(HttpStatusCode.OK, response.Status);
        var payload = JsonSerializer.SerializeToElement(response, ModelsJsonContext.Default.CommandResponse);
        return payload.GetProperty("results").Deserialize(MonitorJsonContext.Default.TracePortalLinkResult)!;
    }

    private static Dictionary<string, JsonElement> Decode(string url, string extension, string view)
    {
        var uri = new Uri(url);
        Assert.Equal("https", uri.Scheme);
        Assert.Equal("portal.azure.com", uri.Host);
        Assert.Empty(uri.Query);
        var segments = uri.Fragment.Split('/');
        Assert.Equal(["#view", extension, view], segments.Take(3));
        var result = new Dictionary<string, JsonElement>();
        for (var i = 3; i < segments.Length; i += 2)
        {
            var value = Uri.UnescapeDataString(segments[i + 1]);
            var key = segments[i];
            var typed = key.EndsWith('~');
            result.Add(typed ? key[..^1] : key, typed
                ? JsonSerializer.Deserialize(value, MonitorJsonContext.Default.JsonElement)
                : JsonSerializer.SerializeToElement(value, MonitorJsonContext.Default.String));
        }
        return result;
    }
}
