// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.AppService.Commands;
using Azure.Mcp.Tools.AppService.Services;
using Azure.Mcp.Tools.AppService.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.AppService.Tests.Services;

public sealed class AppServiceServiceDiagnosticTests
{
    [Fact]
    public async Task DiagnoseDetectorAsync_FormatsTimeWindowInUtc24HourClock()
    {
        const string payload = """
            {
              "properties": {
                "metadata": {
                  "id": "restart-detector", "name": "Restarts", "type": "Detector",
                  "description": "App restarts", "category": "Availability"
                },
                "dataset": []
              }
            }
            """;
        var (service, client, handler) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload)
        });
        using (client)
        using (handler)
        {
            await service.DiagnoseDetectorAsync(
                "00000000-0000-0000-0000-000000000001",
                "rs",
                "app",
                "restart-detector",
                new DateTimeOffset(2026, 11, 10, 16, 0, 0, TimeSpan.FromHours(-8)),
                new DateTimeOffset(2026, 11, 11, 15, 59, 0, TimeSpan.FromHours(-8)),
                cancellationToken: TestContext.Current.CancellationToken);

            var requestUri = Assert.Single(handler.RequestUris);
            var query = Uri.UnescapeDataString(requestUri.Query);
            Assert.Contains("startTime=2026-11-11T00:00", query);
            Assert.Contains("endTime=2026-11-11T23:59", query);
        }
    }

    [Fact]
    public async Task DiagnoseDetectorAsync_UpstreamBadRequestPreservesStatusCode()
    {
        var (service, client, handler) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("Invalid diagnostic time range.")
        });
        using (client)
        using (handler)
        {
            var exception = await Assert.ThrowsAsync<RequestFailedException>(() =>
                service.DiagnoseDetectorAsync(
                    "00000000-0000-0000-0000-000000000001",
                    "rs",
                    "app",
                    "restart-detector",
                    cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal((int)HttpStatusCode.BadRequest, exception.Status);
            Assert.Contains("Invalid diagnostic time range.", exception.Message);
        }
    }

    [Fact]
    public async Task DiagnoseDetectorAsync_PreservesTablesAndRenderingPropertiesFromArm()
    {
        JsonElement diagnoses = await GetDiagnosesAsync("""
            [
              {
                "table": {
                  "tableName": "Restarts",
                  "columns": [
                    {"columnName": "Message", "dataType": "String"},
                    {"columnName": "Count", "dataType": "Int32"}
                  ],
                  "rows": [["<markdown>No application stop event is detected.</markdown>", "0"], [null, "0"]]
                },
                "renderingProperties": {"type": 7, "title": "Restart insights", "isVisible": true}
              },
              {
                "table": {"tableName": "Timeline", "columns": [], "rows": []},
                "renderingProperties": {"type": 2, "graphOptions": {"chart": {"height": 300}}}
              },
              {"table": null}
            ]
            """);

        Assert.Equal("restart-detector", diagnoses.GetProperty("detector").GetProperty("id").GetString());
        JsonElement datasets = diagnoses.GetProperty("datasets");
        Assert.Equal(3, datasets.GetArrayLength());

        JsonElement table = datasets[0].GetProperty("Table");
        Assert.Equal("Restarts", table.GetProperty("tableName").GetString());
        JsonElement columns = table.GetProperty("columns");
        Assert.Equal("Message", columns[0].GetProperty("columnName").GetString());
        Assert.Equal("Int32", columns[1].GetProperty("dataType").GetString());
        JsonElement rows = table.GetProperty("rows");
        Assert.Equal("<markdown>No application stop event is detected.</markdown>", rows[0][0].GetString());
        Assert.Equal("0", rows[0][1].GetString());
        Assert.Equal(JsonValueKind.Null, rows[1][0].ValueKind);

        JsonElement rendering = datasets[0].GetProperty("RenderingProperties");
        Assert.Equal(7, rendering.GetProperty("type").GetInt32());
        Assert.True(rendering.GetProperty("isVisible").GetBoolean());
        Assert.Empty(datasets[1].GetProperty("Table").GetProperty("rows").EnumerateArray());
        Assert.Equal(300, datasets[1].GetProperty("RenderingProperties").GetProperty("graphOptions")
            .GetProperty("chart").GetProperty("height").GetInt32());
        Assert.Equal(JsonValueKind.Null, datasets[2].GetProperty("Table").ValueKind);
        Assert.Equal(JsonValueKind.Null, datasets[2].GetProperty("RenderingProperties").ValueKind);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    public async Task DiagnoseDetectorAsync_WithoutDatasets_ReturnsEmptyList(string dataset)
    {
        JsonElement diagnoses = await GetDiagnosesAsync(dataset);

        Assert.Empty(diagnoses.GetProperty("datasets").EnumerateArray());
    }

    private static async Task<JsonElement> GetDiagnosesAsync(string dataset)
    {
        string payload = $$"""
            {
              "properties": {
                "metadata": {
                  "id": "restart-detector", "name": "Restarts", "type": "Detector",
                  "description": "App restarts", "category": "Availability"
                },
                "dataset": {{dataset}}
              }
            }
            """;
        var (service, client, handler) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload)
        });
        using (client)
        using (handler)
        {
            var result = await service.DiagnoseDetectorAsync(
                "00000000-0000-0000-0000-000000000001", "rs", "app", "restart-detector",
                cancellationToken: TestContext.Current.CancellationToken);

            return JsonSerializer.SerializeToElement(result, AppServiceJsonContext.Default.DiagnosisResults);
        }
    }

    private static (AppServiceService Service, HttpClient Client, RecordingHttpMessageHandler Handler) CreateService(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
    {
        var handler = new RecordingHttpMessageHandler(responseFactory);
        var client = new HttpClient(handler, disposeHandler: false);
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        azureService.GetTokenCredentialAsync(null, Arg.Any<CancellationToken>()).Returns(credential);
        azureService.GetClient().Returns(client);
        var service = new AppServiceService(azureService, NullLogger<AppServiceService>.Instance);
        return (service, client, handler);
    }
}
