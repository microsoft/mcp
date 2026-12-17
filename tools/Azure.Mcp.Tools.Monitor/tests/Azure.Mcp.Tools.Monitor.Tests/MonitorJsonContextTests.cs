// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.ActivityLog;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Commands.Ingestion;
using Azure.Mcp.Tools.Monitor.Commands.Instrumentation;
using Azure.Mcp.Tools.Monitor.Commands.Log;
using Azure.Mcp.Tools.Monitor.Commands.Metrics;
using Azure.Mcp.Tools.Monitor.Commands.WebTests;
using Azure.Mcp.Tools.Monitor.Commands.Workspace;
using Azure.Mcp.Tools.Monitor.Models;
using Azure.Mcp.Tools.Monitor.Models.ActivityLog;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.Ingestion;
using Azure.Mcp.Tools.Monitor.Models.Instrumentation;
using Azure.Mcp.Tools.Monitor.Models.Log;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Models.WebTests;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager.ApplicationInsights.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests;

public sealed class MonitorJsonContextTests
{
    // Captured from the unchanged result types with the original context options.
    private const string EmptyWebTestBaseline = """
        {"webTest":{"resourceName":"web","location":"west","resourceGroup":null,"id":null,"kind":null,"webTestName":null,"isEnabled":false,"syntheticMonitorId":null,"frequencyInSeconds":0,"timeoutInSeconds":null,"isRetryEnabled":false,"locations":[],"request":{"requestUri":"https://example.com/","headers":[],"httpVerb":null,"requestBody":null,"parseDependentRequests":false,"followRedirects":false},"validationRules":{"contentValidation":{"contentMatch":null,"ignoreCase":null,"passIfTextFound":null},"checkSsl":false,"sslCertRemainingLifetimeCheck":null,"expectedHttpStatusCode":0,"ignoreHttpStatusCode":false},"appInsightsComponentId":null}}
        """;
    private const string PopulatedWebTestBaseline = """
        {"webTest":{"resourceName":"web","location":"west","resourceGroup":null,"id":null,"kind":null,"webTestName":null,"isEnabled":false,"syntheticMonitorId":null,"frequencyInSeconds":0,"timeoutInSeconds":null,"isRetryEnabled":false,"locations":[],"request":{"requestUri":"https://example.com/","headers":[{"headerFieldName":"Accept","headerFieldValue":"application/json"}],"httpVerb":"POST","requestBody":"{\u0022value\u0022:1}","parseDependentRequests":false,"followRedirects":true},"validationRules":{"contentValidation":{"contentMatch":"healthy","ignoreCase":false,"passIfTextFound":true},"checkSsl":true,"sslCertRemainingLifetimeCheck":14,"expectedHttpStatusCode":204,"ignoreHttpStatusCode":true},"appInsightsComponentId":null}}
        """;
    private const string PopulatedWebTestReadBaseline = """
        {"webTest":{"resourceName":"web","location":"west","resourceGroup":null,"id":null,"kind":null,"webTestName":null,"isEnabled":false,"syntheticMonitorId":null,"frequencyInSeconds":0,"timeoutInSeconds":null,"isRetryEnabled":false,"locations":[],"request":{"requestUri":"https://example.com/","headers":[],"httpVerb":"POST","requestBody":"{\u0022value\u0022:1}","parseDependentRequests":false,"followRedirects":true},"validationRules":{"contentValidation":{"contentMatch":"healthy","ignoreCase":false,"passIfTextFound":true},"checkSsl":true,"sslCertRemainingLifetimeCheck":14,"expectedHttpStatusCode":204,"ignoreHttpStatusCode":true},"appInsightsComponentId":null}}
        """;

    [Fact]
    public void LogSearchResult_PreservesNullErrorDefaultsAndNullCells()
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
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("error").ValueKind);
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
    public void ActivityLogResult_PreservesNestedNullsAndEnumConverter()
    {
        var result = new ActivityLogEventData
        {
            Description = "Resource updated",
            ResourceId = "/subscriptions/sub/resourceGroups/rg",
            OperationName = new ActivityLogLocalizableString { Value = "write", LocalizedValue = "Write" },
            Level = ActivityLogEventLevel.Informational,
            EventTimestamp = "2026-01-01T00:00:00Z",
            Properties = new Dictionary<string, object> { ["nullValue"] = null! }
        };

        var response = new ActivityLogListCommand.ActivityLogListCommandResult([result]);
        var payload = JsonSerializer.SerializeToElement(response, MonitorJsonContext.Default.ActivityLogListCommandResult);
        var activity = payload.GetProperty("activityLogs")[0];

        Assert.Equal(JsonValueKind.Null, activity.GetProperty("caller").ValueKind);
        Assert.Equal(JsonValueKind.Null, activity.GetProperty("category").ValueKind);
        Assert.Equal(JsonValueKind.Null, activity.GetProperty("status").ValueKind);
        Assert.Equal(JsonValueKind.Null, activity.GetProperty("subscriptionId").ValueKind);
        Assert.Equal("write", activity.GetProperty("operationName").GetProperty("value").GetString());
        Assert.Equal("Write", activity.GetProperty("operationName").GetProperty("localizedValue").GetString());
        Assert.Equal("Informational", activity.GetProperty("level").GetString());
        Assert.Equal(JsonValueKind.Null, activity.GetProperty("properties").GetProperty("nullValue").ValueKind);

        var apiResponse = JsonSerializer.Deserialize(
            """{"value":[{"description":"Resource updated","resourceId":"/resource","operationName":{"value":"write","localizedValue":"Write"},"level":"Informational","eventTimestamp":"2026-01-01T00:00:00Z","properties":{}}],"nextLink":"https://example.com/next"}""",
            MonitorJsonContext.Default.ActivityLogListResponse);
        var activityResponse = Assert.IsType<ActivityLogListResponse>(apiResponse);
        Assert.Equal("https://example.com/next", activityResponse.NextLink);
        var apiActivity = Assert.Single(activityResponse.Value);
        Assert.Equal("/resource", apiActivity.ResourceId);
        Assert.Equal("Write", apiActivity.OperationName.LocalizedValue);
        Assert.Equal(ActivityLogEventLevel.Informational, apiActivity.Level);
    }

    [Fact]
    public void MetricsResult_PreservesExplicitNamesAndRoundingConverter()
    {
        var result = new MetricsQueryCommand.MetricsQueryCommandResult(
            [new MetricResult
            {
                TimeSeries =
                [
                    new MetricTimeSeries { Metadata = null!, AvgBuckets = [1.234, 0] },
                    new MetricTimeSeries { Metadata = [] }
                ]
            }]);

        var payload = JsonSerializer.SerializeToElement(result, MonitorJsonContext.Default.MetricsQueryCommandResult);
        var timeSeries = payload.GetProperty("results")[0].GetProperty("timeSeries");
        var series = timeSeries[0];

        Assert.Equal(1.23, series.GetProperty("avgBuckets")[0].GetDouble());
        Assert.Equal(0, series.GetProperty("avgBuckets")[1].GetDouble());
        Assert.False(series.TryGetProperty("minBuckets", out _));
        Assert.False(series.TryGetProperty("metadata", out _));
        Assert.False(series.TryGetProperty("AvgBuckets", out _));
        Assert.Empty(timeSeries[1].GetProperty("metadata").EnumerateObject());
    }

    [Fact]
    public void ResultModels_PreserveNullsAndExistingExplicitOmission()
    {
        var learning = JsonSerializer.SerializeToElement(
            new GetLearningResourceCommand.GetLearningResourceCommandResult(null, "content"),
            MonitorJsonContext.Default.GetLearningResourceCommandResult);
        Assert.Equal(JsonValueKind.Null, learning.GetProperty("resources").ValueKind);
        Assert.Equal("content", learning.GetProperty("content").GetString());
        var learningList = JsonSerializer.SerializeToElement(
            new GetLearningResourceCommand.GetLearningResourceCommandResult([], null),
            MonitorJsonContext.Default.GetLearningResourceCommandResult);
        Assert.Empty(learningList.GetProperty("resources").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, learningList.GetProperty("content").ValueKind);

        var health = JsonSerializer.SerializeToElement(
            new HealthModelGetCommand.HealthModelGetCommandResult(new HealthModelDetail
            {
                Identity = new HealthModelIdentity()
            }),
            MonitorJsonContext.Default.HealthModelGetCommandResult).GetProperty("healthModel");
        Assert.Equal(JsonValueKind.Null, health.GetProperty("name").ValueKind);
        Assert.Equal(JsonValueKind.Null, health.GetProperty("healthState").ValueKind);
        Assert.Equal(JsonValueKind.Null, health.GetProperty("identity").GetProperty("principalId").ValueKind);
        Assert.Equal(JsonValueKind.Null, health.GetProperty("tags").ValueKind);

        var inspection = JsonSerializer.SerializeToElement(
            new HealthModelInspectResult(
                [new HealthModelInspectItem(null, JsonSerializer.SerializeToElement(new Dictionary<string, string>()))],
                0,
                Truncated: false),
            MonitorJsonContext.Default.HealthModelInspectResult);
        Assert.False(inspection.GetProperty("truncated").GetBoolean());
        Assert.False(inspection.TryGetProperty("nextCursor", out _));
        Assert.False(inspection.GetProperty("entities")[0].TryGetProperty("path", out _));

        var ingestion = JsonSerializer.SerializeToElement(
            new IngestionValidationResult(false, null, null, 0, false, [new(null, null, "error")], []),
            MonitorJsonContext.Default.IngestionValidationResult);
        Assert.Equal(JsonValueKind.Null, ingestion.GetProperty("dataCollectionRule").ValueKind);
        Assert.Equal(JsonValueKind.Null, ingestion.GetProperty("stream").ValueKind);
        Assert.Equal(JsonValueKind.Null, ingestion.GetProperty("errors")[0].GetProperty("recordIndex").ValueKind);
        Assert.Equal(JsonValueKind.Null, ingestion.GetProperty("errors")[0].GetProperty("column").ValueKind);
        Assert.False(ingestion.GetProperty("isValid").GetBoolean());
        Assert.Equal(0, ingestion.GetProperty("recordCount").GetInt32());
        Assert.Empty(ingestion.GetProperty("warnings").EnumerateArray());

        var trace = JsonSerializer.SerializeToElement(
            new TraceQueryCommandResult(new TraceQueryResult { OperationId = "id", Status = "Running" }),
            MonitorJsonContext.Default.TraceQueryCommandResult).GetProperty("result");
        Assert.Equal(JsonValueKind.Null, trace.GetProperty("payload").ValueKind);
        var traceFields = JsonSerializer.SerializeToElement(
            new TraceFieldNames
            {
                TraceFields = [new TraceFieldName { Name = "name", DataType = "string" }],
                SpanFields = []
            },
            MonitorJsonContext.Default.TraceFieldNames);
        Assert.Equal(JsonValueKind.Null, traceFields.GetProperty("traceFields")[0].GetProperty("fields").ValueKind);
        Assert.Empty(traceFields.GetProperty("spanFields").EnumerateArray());

        var definitions = JsonSerializer.SerializeToElement(
            new MetricsDefinitionsCommand.MetricsDefinitionsCommandResult(
                [new MetricDefinition { Unit = null, IsDimensionRequired = false, PrimaryAggregationType = "Average" }], "ok"),
            MonitorJsonContext.Default.MetricsDefinitionsCommandResult).GetProperty("results")[0];
        Assert.Equal(JsonValueKind.Null, definitions.GetProperty("description").ValueKind);
        Assert.Equal(JsonValueKind.Null, definitions.GetProperty("unit").ValueKind);
        Assert.Equal("Average", definitions.GetProperty("defaultAggregation").GetString());
        Assert.False(definitions.TryGetProperty("primaryAggregationType", out _));
        Assert.False(definitions.GetProperty("isDimensionRequiredWhenQuerying").GetBoolean());
        Assert.False(definitions.TryGetProperty("isDimensionRequired", out _));
        Assert.Empty(definitions.GetProperty("allowedIntervals").EnumerateArray());
    }

    [Fact]
    public void OnboardingInstrumentation_PreservesCamelCaseInputAndOutput()
    {
        const string json = """
            {
                "metadata": { "lastUpdated": "2026-01-01", "source": "registry", "distroSource": "docs" },
                "azureMonitorPackages": ["azure-monitor-opentelemetry"],
                "openTelemetryCorePackages": ["opentelemetry-api"],
                "applicationInsightsPackages": ["applicationinsights"],
                "distroInstrumentations": ["openai"],
                "instrumentations": {
                    "genai": [{
                        "libraryName": "openai",
                        "displayName": "OpenAI",
                        "moduleName": "openai",
                        "instrumentationPackage": "opentelemetry-instrumentation-openai",
                        "inDistro": true,
                        "note": "example"
                    }]
                }
            }
            """;

        var data = JsonSerializer.Deserialize(json, OnboardingJsonContext.Default.InstrumentationData);
        Assert.NotNull(data);
        Assert.Equal("2026-01-01", data.Metadata?.LastUpdated);
        Assert.Equal("opentelemetry-api", Assert.Single(data.OpenTelemetryCorePackages));
        Assert.NotNull(data.Instrumentations);
        Assert.NotNull(data.Instrumentations.Genai);
        var instrumentation = Assert.Single(data.Instrumentations.Genai);
        Assert.Equal("openai", instrumentation.LibraryName);
        Assert.True(instrumentation.InDistro);

        var payload = JsonSerializer.SerializeToElement(data, OnboardingJsonContext.Default.InstrumentationData);
        Assert.Equal("registry", payload.GetProperty("metadata").GetProperty("source").GetString());
        var item = payload.GetProperty("instrumentations").GetProperty("genai")[0];
        Assert.Equal("openai", item.GetProperty("libraryName").GetString());
        Assert.True(item.GetProperty("inDistro").GetBoolean());
        Assert.False(item.TryGetProperty("category", out _));
    }

    [Fact]
    public void WorkspaceList_OmitsRuntimeNullNonNullableProperties()
    {
        var result = new WorkspaceListCommand.WorkspaceListCommandResult(
            [new WorkspaceInfo { Name = null!, CustomerId = string.Empty }]);

        var workspace = JsonSerializer.SerializeToElement(
            result, MonitorJsonContext.Default.WorkspaceListCommandResult).GetProperty("workspaces")[0];
        Assert.False(workspace.TryGetProperty("name", out _));
        Assert.Equal(string.Empty, workspace.GetProperty("customerId").GetString());

        var empty = JsonSerializer.SerializeToElement(
            new WorkspaceListCommand.WorkspaceListCommandResult([]),
            MonitorJsonContext.Default.WorkspaceListCommandResult);
        Assert.Empty(empty.GetProperty("workspaces").EnumerateArray());

        var missing = JsonSerializer.SerializeToElement(
            new WorkspaceListCommand.WorkspaceListCommandResult(null!),
            MonitorJsonContext.Default.WorkspaceListCommandResult);
        Assert.False(missing.TryGetProperty("workspaces", out _));
    }

    [Fact]
    public void WebTestResults_PreserveSdkObjectsAndExplicitWrapperOmission()
    {
        var request = new WebTestRequest
        {
            RequestUri = new Uri("https://example.com/"),
            HttpVerb = null,
            RequestBody = null,
            FollowRedirects = false,
            ParseDependentRequests = false
        };
        var validation = new WebTestValidationRules
        {
            ContentValidation = new WebTestContentValidation(),
            ExpectedHttpStatusCode = 0,
            IgnoreHttpStatusCode = false,
            CheckSsl = false,
            SslCertRemainingLifetimeCheck = null
        };
        var webTest = new WebTestDetailedInfo
        {
            ResourceName = "web",
            Location = "west",
            IsEnabled = false,
            FrequencyInSeconds = 0,
            TimeoutInSeconds = null,
            Locations = [],
            Request = request,
            ValidationRules = validation
        };

        var payload = JsonSerializer.SerializeToElement(
            new WebTestsGetCommand.WebTestsGetCommandResult(webTest, null),
            MonitorJsonContext.Default.WebTestsGetCommandResult);
        Assert.Equal(EmptyWebTestBaseline, payload.GetRawText());
        Assert.False(payload.TryGetProperty("webTests", out _));
        var detailed = payload.GetProperty("webTest");
        Assert.Equal(JsonValueKind.Null, detailed.GetProperty("resourceGroup").ValueKind);
        Assert.Equal(JsonValueKind.Null, detailed.GetProperty("timeoutInSeconds").ValueKind);
        Assert.False(detailed.GetProperty("isEnabled").GetBoolean());
        Assert.False(detailed.GetProperty("isRetryEnabled").GetBoolean());
        Assert.Equal(0, detailed.GetProperty("frequencyInSeconds").GetInt32());
        Assert.Empty(detailed.GetProperty("locations").EnumerateArray());

        var sdkRequest = detailed.GetProperty("request");
        var sdkValidation = detailed.GetProperty("validationRules");
        Assert.Equal(JsonValueKind.Null, sdkRequest.GetProperty("requestBody").ValueKind);
        Assert.Equal(JsonValueKind.Null, sdkRequest.GetProperty("httpVerb").ValueKind);
        Assert.False(sdkRequest.GetProperty("followRedirects").GetBoolean());
        Assert.Empty(sdkRequest.GetProperty("headers").EnumerateArray());
        Assert.Equal(0, sdkValidation.GetProperty("expectedHttpStatusCode").GetInt32());
        Assert.False(sdkValidation.GetProperty("checkSsl").GetBoolean());
        Assert.Equal(JsonValueKind.Null, sdkValidation.GetProperty("sslCertRemainingLifetimeCheck").ValueKind);
        var contentValidation = sdkValidation.GetProperty("contentValidation");
        Assert.Equal(JsonValueKind.Null, contentValidation.GetProperty("contentMatch").ValueKind);
        Assert.Equal(JsonValueKind.Null, contentValidation.GetProperty("ignoreCase").ValueKind);
        Assert.Equal(JsonValueKind.Null, contentValidation.GetProperty("passIfTextFound").ValueKind);

        var roundTrip = JsonSerializer.Deserialize(payload, MonitorJsonContext.Default.WebTestsGetCommandResult);
        Assert.NotNull(roundTrip);
        var roundTripWebTest = Assert.IsType<WebTestDetailedInfo>(roundTrip.WebTest);
        var roundTripRequest = Assert.IsType<WebTestRequest>(roundTripWebTest.Request);
        var roundTripValidation = Assert.IsType<WebTestValidationRules>(roundTripWebTest.ValidationRules);
        Assert.Equal(false, roundTripRequest.FollowRedirects);
        Assert.Equal(0, roundTripValidation.ExpectedHttpStatusCode);
        Assert.Null(Assert.IsType<WebTestContentValidation>(roundTripValidation.ContentValidation).ContentMatch);
        Assert.Equal(
            EmptyWebTestBaseline,
            JsonSerializer.Serialize(roundTrip, MonitorJsonContext.Default.WebTestsGetCommandResult));

        var withoutSdkObjects = JsonSerializer.SerializeToElement(
            new WebTestsGetCommand.WebTestsGetCommandResult(
                new WebTestDetailedInfo { ResourceName = "web", Location = "west" }, null),
            MonitorJsonContext.Default.WebTestsGetCommandResult).GetProperty("webTest");
        Assert.Equal(JsonValueKind.Null, withoutSdkObjects.GetProperty("request").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutSdkObjects.GetProperty("validationRules").ValueKind);
    }

    [Fact]
    public void WebTestResults_PreservePopulatedSdkObjects()
    {
        var request = new WebTestRequest
        {
            RequestUri = new Uri("https://example.com/"),
            HttpVerb = "POST",
            RequestBody = """{"value":1}""",
            FollowRedirects = true,
            ParseDependentRequests = false
        };
        request.Headers.Add(new WebTestRequestHeaderField
        {
            HeaderFieldName = "Accept",
            HeaderFieldValue = "application/json"
        });
        var result = new WebTestsGetCommand.WebTestsGetCommandResult(
            new WebTestDetailedInfo
            {
                ResourceName = "web",
                Location = "west",
                IsEnabled = false,
                FrequencyInSeconds = 0,
                TimeoutInSeconds = null,
                Locations = [],
                Request = request,
                ValidationRules = new WebTestValidationRules
                {
                    ContentValidation = new WebTestContentValidation
                    {
                        ContentMatch = "healthy",
                        IgnoreCase = false,
                        PassIfTextFound = true
                    },
                    ExpectedHttpStatusCode = 204,
                    IgnoreHttpStatusCode = true,
                    CheckSsl = true,
                    SslCertRemainingLifetimeCheck = 14
                }
            },
            null);

        var payload = JsonSerializer.SerializeToElement(result, MonitorJsonContext.Default.WebTestsGetCommandResult);
        Assert.Equal(PopulatedWebTestBaseline, payload.GetRawText());
        var detail = payload.GetProperty("webTest");
        var header = detail.GetProperty("request").GetProperty("headers")[0];
        Assert.Equal("Accept", header.GetProperty("headerFieldName").GetString());
        Assert.Equal("application/json", header.GetProperty("headerFieldValue").GetString());
        var content = detail.GetProperty("validationRules").GetProperty("contentValidation");
        Assert.Equal("healthy", content.GetProperty("contentMatch").GetString());
        Assert.False(content.GetProperty("ignoreCase").GetBoolean());
        Assert.True(content.GetProperty("passIfTextFound").GetBoolean());

        var roundTrip = JsonSerializer.Deserialize(payload, MonitorJsonContext.Default.WebTestsGetCommandResult);
        var roundTripRequest = Assert.IsType<WebTestRequest>(Assert.IsType<WebTestDetailedInfo>(roundTrip?.WebTest).Request);
        Assert.Equal("POST", roundTripRequest.HttpVerb);
        Assert.Equal("""{"value":1}""", roundTripRequest.RequestBody);
        Assert.Equal(
            PopulatedWebTestReadBaseline,
            JsonSerializer.Serialize(roundTrip, MonitorJsonContext.Default.WebTestsGetCommandResult));
    }

    [Fact]
    public void WebTestResults_ReadHonorsCaseInsensitiveOptions()
    {
        var context = new MonitorJsonContext(new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        });
        const string json = """
            {
                "webTest": {
                    "resourceName": "web",
                    "location": "west",
                    "request": { "HttpVerb": "POST" },
                    "validationRules": { "ContentValidation": { "ContentMatch": "healthy" } }
                }
            }
            """;

        var result = JsonSerializer.Deserialize(json, context.WebTestsGetCommandResult);
        var webTest = Assert.IsType<WebTestDetailedInfo>(result?.WebTest);
        Assert.Equal("POST", Assert.IsType<WebTestRequest>(webTest.Request).HttpVerb);
        var validation = Assert.IsType<WebTestValidationRules>(webTest.ValidationRules);
        Assert.Equal("healthy", Assert.IsType<WebTestContentValidation>(validation.ContentValidation).ContentMatch);
    }

    [Fact]
    public void WebTestResults_WriteHonorsNonDefaultOptions()
    {
        var context = new MonitorJsonContext(new JsonSerializerOptions());
        var result = new WebTestsGetCommand.WebTestsGetCommandResult(
            new WebTestDetailedInfo
            {
                ResourceName = "web",
                Location = "west",
                Request = new WebTestRequest { HttpVerb = null },
                ValidationRules = new WebTestValidationRules { ContentValidation = new WebTestContentValidation() }
            },
            null);

        var detail = JsonSerializer.SerializeToElement(result, context.WebTestsGetCommandResult).GetProperty("WebTest");
        Assert.Equal("web", detail.GetProperty("ResourceName").GetString());
        Assert.False(detail.TryGetProperty("resourceName", out _));
        var request = detail.GetProperty("Request");
        Assert.Equal(JsonValueKind.Null, request.GetProperty("HttpVerb").ValueKind);
        Assert.False(request.TryGetProperty("httpVerb", out _));
        var content = detail.GetProperty("ValidationRules").GetProperty("ContentValidation");
        Assert.Equal(JsonValueKind.Null, content.GetProperty("ContentMatch").ValueKind);
    }

    [Fact]
    public void HealthModelInspection_OmitsAbsentFieldsAndPreservesPopulatedFields()
    {
        var typeInfo = MonitorJsonContext.Default.HealthModelInspectResult;
        var entity = JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["name"] = "api" });
        var empty = JsonSerializer.SerializeToElement(
            new HealthModelInspectResult([new(null, entity)], 0), typeInfo);
        Assert.Equal(2, empty.EnumerateObject().Count());
        Assert.Equal("entity", Assert.Single(empty.GetProperty("entities")[0].EnumerateObject()).Name);

        var readAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var populated = new HealthModelInspectResult(
            [new("api", entity, entity, [], entity, [])], 0, "cursor", false, [], "id", readAt);
        var payload = JsonSerializer.SerializeToElement(populated, typeInfo);
        Assert.Equal("cursor", payload.GetProperty("nextCursor").GetString());
        Assert.False(payload.GetProperty("truncated").GetBoolean());
        Assert.Empty(payload.GetProperty("signalDefinitions").EnumerateArray());
        Assert.Equal("id", payload.GetProperty("id").GetString());
        Assert.Equal(readAt, payload.GetProperty("readAt").GetDateTimeOffset());
        var item = payload.GetProperty("entities")[0];
        Assert.Equal("api", item.GetProperty("path").GetString());
        Assert.Equal("api", item.GetProperty("history").GetProperty("name").GetString());
        Assert.Empty(item.GetProperty("signalHistory").EnumerateArray());
        Assert.Equal("api", item.GetProperty("annotations").GetProperty("name").GetString());
        Assert.Empty(item.GetProperty("errors").EnumerateArray());

        var roundTrip = JsonSerializer.Deserialize(payload, typeInfo);
        Assert.NotNull(roundTrip);
        Assert.Equal(payload.GetRawText(), JsonSerializer.Serialize(roundTrip, typeInfo));
    }

    [Fact]
    public void WebTestResults_ListOmitsAbsentDetail()
    {
        var payload = JsonSerializer.SerializeToElement(
            new WebTestsGetCommand.WebTestsGetCommandResult(null, []),
            MonitorJsonContext.Default.WebTestsGetCommandResult);
        Assert.Equal("webTests", Assert.Single(payload.EnumerateObject()).Name);
        Assert.Empty(payload.GetProperty("webTests").EnumerateArray());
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
        Assert.Equal(0, payload.GetProperty("options").GetProperty("maxResults").GetInt32());
        Assert.False(payload.GetProperty("options").GetProperty("includeSamples").GetBoolean());
        Assert.False(payload.GetProperty("options").TryGetProperty("resolveTraceLinks", out _));
        Assert.False(payload.GetProperty("options").TryGetProperty("includeRollups", out _));
        Assert.False(payload.GetProperty("options").TryGetProperty("excludeSubtreePrefixes", out _));
        Assert.False(payload.GetProperty("options").TryGetProperty("deprioritizeSubtreePrefixes", out _));

        var page = JsonSerializer.SerializeToElement(
            new TraceQueryPage { Value = [] }, MonitorJsonContext.Default.TraceQueryPage);
        Assert.Empty(page.GetProperty("value").EnumerateArray());
        Assert.False(page.TryGetProperty("nextLink", out _));
        var missingRows = JsonSerializer.SerializeToElement(
            new TraceQueryPage(), MonitorJsonContext.Default.TraceQueryPage);
        Assert.False(missingRows.TryGetProperty("value", out _));

        request = new TraceQueryRequest
        {
            TraceAccountId = "account",
            Query = "query",
            Language = "KQL",
            TimeRange = new TraceQueryTimeRange { StartTime = "start", EndTime = "end" },
            TraceId = "trace",
            Options = new TraceQueryOptionsBody
            {
                MaxResults = 0,
                ResolveTraceLinks = false,
                IncludeSamples = false,
                IncludeRollups = false,
                ExcludeSubtreePrefixes = [],
                DeprioritizeSubtreePrefixes = []
            }
        };
        var populated = JsonSerializer.SerializeToElement(request, MonitorJsonContext.Default.TraceQueryRequest);
        Assert.Equal("trace", populated.GetProperty("traceId").GetString());
        var options = populated.GetProperty("options");
        Assert.False(options.GetProperty("resolveTraceLinks").GetBoolean());
        Assert.False(options.GetProperty("includeSamples").GetBoolean());
        Assert.False(options.GetProperty("includeRollups").GetBoolean());
        Assert.Empty(options.GetProperty("excludeSubtreePrefixes").EnumerateArray());
        Assert.Empty(options.GetProperty("deprioritizeSubtreePrefixes").EnumerateArray());
        var roundTrip = JsonSerializer.Deserialize(populated, MonitorJsonContext.Default.TraceQueryRequest);
        Assert.NotNull(roundTrip);
        Assert.Equal(populated.GetRawText(), JsonSerializer.Serialize(roundTrip, MonitorJsonContext.Default.TraceQueryRequest));
    }

    [Fact]
    public async Task TypedResults_AdvertisedSchemasMatchPreMigration()
    {
        var resolver = Substitute.For<ISubscriptionResolver>();
        var ingestionService = Substitute.For<IMonitorIngestionService>();
        // Captured from the unchanged result types with the original context options.
        (IBaseCommand Command, string ExpectedSchema)[] commands =
        [
            (new WorkspaceLogSearchCommand(
                Substitute.For<ILogger<WorkspaceLogSearchCommand>>(),
                Substitute.For<IMonitorLogSearchService>(),
                resolver),
                """{"type":"object","properties":{"table":{"type":"string"},"plan":{"type":"string"},"timespan":{"type":"string"},"columns":{"type":"array","items":{"type":"object","properties":{"name":{"type":"string"},"type":{"type":"string"}},"required":["name","type"]}},"rows":{"type":"array","items":{"type":"array"}},"rowCount":{"type":"integer"},"limit":{"type":"integer"},"isPartial":{"type":"boolean"},"error":{"type":["object","null"],"properties":{"code":{"type":"string"},"message":{"type":"string"},"details":{"type":"array","items":{"type":"object","properties":{"code":{"type":"string"},"message":{"type":"string"}},"required":["code","message"]}}},"required":["code","message","details"]}},"required":["table","plan","timespan","columns","rows","rowCount","limit","isPartial","error"]}"""),
            (new HealthModelInspectCommand(Substitute.For<IMonitorHealthModelService>(), resolver),
                """{"type":"object","properties":{"entities":{"type":"array","items":{"type":"object","properties":{"path":{"type":["string","null"]},"entity":true,"history":{"default":null},"signalHistory":{"type":["array","null"],"default":null},"annotations":{"default":null},"errors":{"type":["array","null"],"items":{"type":"string"},"default":null}},"required":["entity"]}},"total":{"type":"integer"},"nextCursor":{"type":["string","null"],"default":null},"truncated":{"type":["boolean","null"],"default":null},"signalDefinitions":{"type":["array","null"],"default":null},"id":{"type":["string","null"],"default":null},"readAt":{"type":["string","null"],"format":"date-time","default":null}},"required":["entities","total"]}"""),
            (new IngestionValidateCommand(Substitute.For<ILogger<IngestionValidateCommand>>(), ingestionService, resolver),
                """{"type":"object","properties":{"isValid":{"type":"boolean"},"dataCollectionRule":{"type":["string","null"]},"stream":{"type":["string","null"]},"recordCount":{"type":"integer"},"schemaChecked":{"type":"boolean"},"errors":{"type":"array","items":{"type":"object","properties":{"recordIndex":{"type":["integer","null"]},"column":{"type":["string","null"]},"message":{"type":"string"}},"required":["recordIndex","column","message"]}},"warnings":{"type":"array","items":{"$ref":"#/properties/errors/items"}}},"required":["isValid","dataCollectionRule","stream","recordCount","schemaChecked","errors","warnings"]}"""),
            (new IngestionUploadCommand(Substitute.For<ILogger<IngestionUploadCommand>>(), ingestionService),
                """{"type":"object","properties":{"status":{"type":"string"},"dataCollectionRule":{"type":"string"},"stream":{"type":"string"},"recordCount":{"type":"integer"}},"required":["status","dataCollectionRule","stream","recordCount"]}""")
        ];

        foreach (var (command, expectedSchema) in commands)
        {
            Assert.NotNull(command.ResultTypeInfo);
            var currentTools = await CreateLoader(command, StructuredOutputMode.Duplicated).ListToolsHandler(
                McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
            var currentSchema = Assert.Single(currentTools.Tools).OutputSchema;
            Assert.NotNull(currentSchema);
            Assert.True(
                JsonNode.DeepEquals(JsonNode.Parse(expectedSchema), JsonNode.Parse(currentSchema.Value.GetRawText())),
                $"Output schema changed for {command.Name}.");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task LogSearch_McpOutputPreservesNullErrorAndTransportBehavior(StructuredOutputMode? mode)
    {
        var result = new WorkspaceLogSearchResult("Logs", "Basic", "P1D", [], [], 0, 20, false, null);
        var service = Substitute.For<IMonitorLogSearchService>();
        service.SearchWorkspaceLogs(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(result);
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns("sub");
        var command = new WorkspaceLogSearchCommand(Substitute.For<ILogger<WorkspaceLogSearchCommand>>(), service, resolver);
        var loader = CreateLoader(command, mode);
        var tools = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        var schema = Assert.Single(tools.Tools).OutputSchema;
        Assert.Equal(mode is not null, schema.HasValue);

        var call = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("monitor_test", new Dictionary<string, object?>
            {
                ["subscription"] = "sub",
                ["resourceGroup"] = "rg",
                ["workspace"] = "workspace",
                ["table"] = "Logs",
                ["query"] = "| take 1",
                ["timespan"] = "P1D"
            }),
            TestContext.Current.CancellationToken);
        Assert.False(call.IsError);
        Assert.Equal(mode is not null, call.StructuredContent.HasValue);
        if (call.StructuredContent is { } structured)
        {
            Assert.Equal(JsonValueKind.Null, structured.GetProperty("error").ValueKind);
        }

        var text = Assert.IsType<TextContentBlock>(Assert.Single(call.Content)).Text;
        if (mode == StructuredOutputMode.Compact)
        {
            Assert.Equal("Response successful. See structuredContent for details.", text);
        }
        else
        {
            using var document = JsonDocument.Parse(text);
            Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("results").GetProperty("error").ValueKind);
        }
    }

    [Fact]
    public async Task UntypedWebTest_McpCompactModeKeepsTextAndOmitsStructuredContent()
    {
        var service = Substitute.For<IMonitorWebTestService>();
        service.ListWebTests(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new List<WebTestSummaryInfo> { new() { ResourceName = "web", Location = "west" } });
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns("sub");
        var command = new WebTestsGetCommand(Substitute.For<ILogger<WebTestsGetCommand>>(), service, resolver);
        Assert.Null(command.ResultTypeInfo);
        var loader = CreateLoader(command, StructuredOutputMode.Compact);

        var tools = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        Assert.Null(Assert.Single(tools.Tools).OutputSchema);
        var call = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("monitor_test", new Dictionary<string, object?> { ["subscription"] = "sub" }),
            TestContext.Current.CancellationToken);
        Assert.False(call.IsError);
        Assert.Null(call.StructuredContent);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(call.Content)).Text;
        using var document = JsonDocument.Parse(text);
        var results = document.RootElement.GetProperty("results");
        Assert.False(results.TryGetProperty("webTest", out _));
        var summary = results.GetProperty("webTests")[0];
        Assert.Equal(JsonValueKind.Null, summary.GetProperty("kind").ValueKind);
        Assert.Equal(JsonValueKind.Null, summary.GetProperty("appInsightsComponentId").ValueKind);
    }

    private static CommandFactoryToolLoader CreateLoader(IBaseCommand command, StructuredOutputMode? mode)
    {
        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(new Dictionary<string, CommandRegistration> { ["monitor_test"] = new(command, "monitor") });
        return new CommandFactoryToolLoader(
            new CommandContextAccessor(),
            factory,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { StructuredOutputMode = mode }),
            Substitute.For<ILogger<CommandFactoryToolLoader>>());
    }
}
