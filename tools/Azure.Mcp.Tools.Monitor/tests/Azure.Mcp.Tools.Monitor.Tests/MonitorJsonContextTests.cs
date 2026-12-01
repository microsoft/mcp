// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.Log;
using Azure.Mcp.Tools.Monitor.Commands.Metrics;
using Azure.Mcp.Tools.Monitor.Models;
using Azure.Mcp.Tools.Monitor.Models.ActivityLog;
using Azure.Mcp.Tools.Monitor.Models.Log;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Tests.Client.Helpers;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests;

public sealed class MonitorJsonContextTests
{
    [Fact]
    public void LogSearchResult_OmitsNullErrorButPreservesDefaultsAndNullCells()
    {
        var result = new WorkspaceLogSearchResult(
            "Logs", "Basic", "P1D", [], [[JsonSerializer.SerializeToElement<string?>(null)]],
            0, 0, false, null);
        var response = ResponseResult.Create(result, MonitorJsonContext.Default.WorkspaceLogSearchResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var payload = document.RootElement;
        Assert.False(payload.TryGetProperty("error", out _));
        Assert.False(payload.TryGetProperty("RowCount", out _));
        Assert.Equal(0, payload.GetProperty("rowCount").GetInt32());
        Assert.Equal(0, payload.GetProperty("limit").GetInt32());
        Assert.False(payload.GetProperty("isPartial").GetBoolean());
        Assert.Empty(payload.GetProperty("columns").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("rows")[0][0].ValueKind);
        var roundTrip = JsonSerializer.Deserialize(payload, MonitorJsonContext.Default.WorkspaceLogSearchResult);
        Assert.NotNull(roundTrip);
        Assert.Null(roundTrip.Error);
    }

    [Fact]
    public void LogSearchResult_PreservesNonNullErrorAndDeserialization()
    {
        var result = new WorkspaceLogSearchResult(
            "Logs", "Basic", "P1D", [], [], 0, 10, true,
            new LogSearchError("PartialError", "Partial response", []));
        var typeInfo = MonitorJsonContext.Default.WorkspaceLogSearchResult;
        var json = JsonSerializer.Serialize(result, typeInfo);
        using var document = JsonDocument.Parse(json);

        Assert.Equal("PartialError", document.RootElement.GetProperty("error").GetProperty("code").GetString());
        var roundTrip = JsonSerializer.Deserialize(json, typeInfo);
        Assert.NotNull(roundTrip);
        Assert.NotNull(roundTrip.Error);
        Assert.Equal("PartialError", roundTrip.Error.Code);
        Assert.True(roundTrip.IsPartial);
    }

    [Fact]
    public void ActivityLogResult_OmitsNestedNullsAndPreservesEnumConverter()
    {
        var result = new ActivityLogEventData
        {
            Description = "Resource updated",
            ResourceId = "/subscriptions/sub/resourceGroups/rg",
            OperationName = new ActivityLogLocalizableString { Value = "write", LocalizedValue = "Write" },
            Level = ActivityLogEventLevel.Informational,
            EventTimestamp = "2026-01-01T00:00:00Z",
            Properties = []
        };

        var response = new ActivityLogListResponse { Value = [result] };
        var payload = JsonSerializer.SerializeToElement(response, MonitorJsonContext.Default.ActivityLogListResponse);
        var activity = payload.GetProperty("value")[0];

        Assert.False(payload.TryGetProperty("nextLink", out _));
        Assert.False(activity.TryGetProperty("caller", out _));
        Assert.Equal("write", activity.GetProperty("operationName").GetProperty("value").GetString());
        Assert.Equal("Write", activity.GetProperty("operationName").GetProperty("localizedValue").GetString());
        Assert.Equal("Informational", activity.GetProperty("level").GetString());
    }

    [Fact]
    public void MetricsResult_PreservesExplicitNamesAndRoundingConverter()
    {
        var result = new MetricsQueryCommand.MetricsQueryCommandResult(
            [new MetricResult { TimeSeries = [new MetricTimeSeries { AvgBuckets = [1.234, 0] }] }]);

        var payload = JsonSerializer.SerializeToElement(result, MonitorJsonContext.Default.MetricsQueryCommandResult);
        var series = payload.GetProperty("results")[0].GetProperty("timeSeries")[0];

        Assert.Equal(1.23, series.GetProperty("avgBuckets")[0].GetDouble());
        Assert.Equal(0, series.GetProperty("avgBuckets")[1].GetDouble());
        Assert.False(series.TryGetProperty("minBuckets", out _));
        Assert.False(series.TryGetProperty("AvgBuckets", out _));
    }

    [Fact]
    public void TraceQueryRequest_PreservesRequestShape()
    {
        var request = new TraceQueryRequest
        {
            TraceAccountId = "account",
            Query = "query",
            Language = "KQL",
            TimeRange = new TraceQueryTimeRange { StartTime = "start", EndTime = "end" },
            Options = new TraceQueryOptionsBody { MaxResults = 0, IncludeSamples = false }
        };

        var payload = JsonSerializer.SerializeToElement(request, MonitorJsonContext.Default.TraceQueryRequest);
        Assert.Equal("account", payload.GetProperty("traceAccountId").GetString());
        Assert.Equal("start", payload.GetProperty("timeRange").GetProperty("startTime").GetString());
        Assert.False(payload.TryGetProperty("traceId", out _));
        Assert.False(payload.GetProperty("options").GetProperty("includeSamples").GetBoolean());
        Assert.False(payload.GetProperty("options").TryGetProperty("resolveTraceLinks", out _));
    }

    [Fact]
    public async Task LogSearchResult_AdvertisedSchemaMatchesPayloadWithoutError()
    {
        var command = new WorkspaceLogSearchCommand(
            Substitute.For<ILogger<WorkspaceLogSearchCommand>>(),
            Substitute.For<IMonitorLogSearchService>(),
            Substitute.For<ISubscriptionResolver>());
        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(new Dictionary<string, CommandRegistration>
        {
            ["monitor_workspace_log_search"] = new(command, "monitor")
        });
        var loader = new CommandFactoryToolLoader(
            new CommandContextAccessor(),
            factory,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
            {
                StructuredOutputMode = StructuredOutputMode.Duplicated
            }),
            Substitute.For<ILogger<CommandFactoryToolLoader>>());

        var tools = await loader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        var schema = Assert.Single(tools.Tools).OutputSchema;
        Assert.NotNull(schema);
        var properties = schema.Value.GetProperty("properties");
        Assert.True(properties.TryGetProperty("rowCount", out _));
        Assert.True(properties.TryGetProperty("isPartial", out _));
        Assert.True(properties.TryGetProperty("error", out _));
        Assert.False(properties.TryGetProperty("RowCount", out _));

        var result = new WorkspaceLogSearchResult("Logs", "Basic", "P1D", [], [], 0, 20, false, null);
        var payload = JsonSerializer.SerializeToElement(result, MonitorJsonContext.Default.WorkspaceLogSearchResult);
        Assert.False(payload.TryGetProperty("error", out _));
        if (schema.Value.TryGetProperty("required", out var required))
        {
            foreach (var property in required.EnumerateArray())
            {
                Assert.True(payload.TryGetProperty(property.GetString()!, out _));
            }
        }
    }
}
