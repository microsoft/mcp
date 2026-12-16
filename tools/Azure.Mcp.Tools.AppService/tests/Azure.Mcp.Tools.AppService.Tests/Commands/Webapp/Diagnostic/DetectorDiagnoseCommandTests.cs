// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AppService.Commands;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Diagnostic;
using Azure.Mcp.Tools.AppService.Models;
using Azure.Mcp.Tools.AppService.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AppService.Tests.Commands.Webapp.Diagnostic;

[Trait("Command", "DetectorDiagnose")]
public class DetectorDiagnoseCommandTests : SubscriptionCommandUnitTestsBase<DetectorDiagnoseCommand, IAppServiceService>
{
    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, null, "PT1H")]
    [InlineData("2023-01-01T00:00:00Z", null, null)]
    [InlineData(null, "2023-01-02T00:00:00Z", null)]
    [InlineData("2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z", null)]
    [InlineData("2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z", "PT1H")]
    public async Task ExecuteAsync_WithValidParameters_CallsServiceWithCorrectArguments(string? startDateTimeString, string? endDateTimeString, string? interval)
    {
        using var table = JsonDocument.Parse("""{"columns": [], "rows": []}""");
        using var rendering = JsonDocument.Parse("""{"type": 7}""");
        var dataset = new DetectorDataset(table.RootElement, rendering.RootElement);
        var expectedValue = new DiagnosisResults([dataset], new DetectorDetails("id", "name", "type", "description", "category", ["analysisType1", "analysisType2"]));

        var startTime = startDateTimeString != null ? DateTimeOffset.Parse(startDateTimeString).ToUniversalTime() : (DateTimeOffset?)null;
        var endTime = endDateTimeString != null ? DateTimeOffset.Parse(endDateTimeString).ToUniversalTime() : (DateTimeOffset?)null;

        // Arrange
        // Set up the mock to return success for any arguments
        Service.DiagnoseDetectorAsync("sub123", "rg1", "test-app", "LinuxMemoryDrillDown", startTime, endTime,

            interval, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expectedValue);

        List<string> unparsedArgs = [
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--app", "test-app",
            "--detector-id", "LinuxMemoryDrillDown"
        ];
        if (startDateTimeString != null)
        {
            unparsedArgs.AddRange(["--start-time", startDateTimeString]);
        }
        if (endDateTimeString != null)
        {
            unparsedArgs.AddRange(["--end-time", endDateTimeString]);
        }
        if (interval != null)
        {
            unparsedArgs.AddRange(["--interval", interval]);
        }

        // Act
        var response = await ExecuteCommandAsync(unparsedArgs.ToArray());

        // Assert
        // Verify that the mock was called with the expected parameters

        await Service.Received(1).DiagnoseDetectorAsync("sub123", "rg1", "test-app", "LinuxMemoryDrillDown",

            startTime, endTime, interval, Arg.Any<string?>(),
            Arg.Any<CancellationToken>());

        var result = ValidateAndDeserializeResponse(response, AppServiceJsonContext.Default.DetectorDiagnoseResult);

        Assert.NotNull(result);
        var actualDataset = Assert.Single(result.Diagnoses.Datasets);
        Assert.NotNull(actualDataset.Table);
        Assert.NotNull(actualDataset.RenderingProperties);
        Assert.Equal(expectedValue.Detector.Id, result.Diagnoses.Detector.Id);
        Assert.Equal(expectedValue.Detector.Name, result.Diagnoses.Detector.Name);
        Assert.Equal(expectedValue.Detector.Type, result.Diagnoses.Detector.Type);
        Assert.Equal(expectedValue.Detector.Description, result.Diagnoses.Detector.Description);
        Assert.Equal(expectedValue.Detector.Category, result.Diagnoses.Detector.Category);
        Assert.Equal(expectedValue.Detector.AnalysisTypes, result.Diagnoses.Detector.AnalysisTypes);
    }

    [Theory]
    [InlineData()] // Missing all parameters
    [InlineData("--subscription", "sub123")] // Missing resource group, app name, and detector name
    [InlineData("--resource-group", "rg1")] // Missing subscription, app name, and detector name
    [InlineData("--app", "app")] // Missing subscription, resource group, and detector name
    [InlineData("--detector-id", "detector")] // Missing subscription, resource group, and app name
    [InlineData("--subscription", "sub123", "--resource-group", "rg1")] // Missing app name and detector name
    [InlineData("--subscription", "sub123", "--app", "test-app")] // Missing resource group and detector name
    [InlineData("--subscription", "sub123", "--detector-id", "LinuxMemoryDrillDown")] // Missing resource group and app name
    [InlineData("--resource-group", "rg1", "--app", "test-app")] // Missing subscription and detector name
    [InlineData("--resource-group", "rg1", "--detector-id", "LinuxMemoryDrillDown")] // Missing subscription and app name
    [InlineData("--app", "test-app", "--detector-id", "LinuxMemoryDrillDown")] // Missing subscription and resource group
    [InlineData("--subscription", "sub123", "--resource-group", "rg1", "--app", "test-app")] // Missing detector name
    [InlineData("--subscription", "sub123", "--resource-group", "rg1", "--detector-id", "LinuxMemoryDrillDown")] // Missing app name
    [InlineData("--subscription", "sub123", "--app", "test-app", "--detector-id", "LinuxMemoryDrillDown")] // Missing resource group
    [InlineData("--resource-group", "rg1", "--app", "test-app", "--detector-id", "LinuxMemoryDrillDown")] // Missing subscription
    public async Task ExecuteAsync_MissingRequiredParameter_ReturnsErrorResponse(params string[] commandArgs)
    {
        // Arrange & Act
        var response = await ExecuteCommandAsync(commandArgs);

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);

        await Service.DidNotReceive().DiagnoseDetectorAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UpstreamBadRequest_ReturnsBadRequestWithoutConnectivityMessage()
    {
        Service.DiagnoseDetectorAsync(
            "sub123",
            "rg1",
            "test-app",
            "LinuxMemoryDrillDown",
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.BadRequest, "Invalid diagnostic time range."));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--app", "test-app",
            "--detector-id", "LinuxMemoryDrillDown");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Invalid diagnostic time range.", response.Message);
        Assert.DoesNotContain("Service unavailable or network connectivity issues", response.Message);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, null, "PT1H")]
    [InlineData("2023-01-01T00:00:00Z", null, null)]
    [InlineData(null, "2023-01-02T00:00:00Z", null)]
    [InlineData("2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z", null)]
    [InlineData("2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z", "PT1H")]
    public async Task ExecuteAsync_ServiceThrowsException_ReturnsErrorResponse(string? startDateTimeString, string? endDateTimeString, string? interval)
    {
        var startTime = startDateTimeString != null ? DateTimeOffset.Parse(startDateTimeString).ToUniversalTime() : (DateTimeOffset?)null;
        var endTime = endDateTimeString != null ? DateTimeOffset.Parse(endDateTimeString).ToUniversalTime() : (DateTimeOffset?)null;

        // Arrange
        // Set up the mock to return success for any arguments
        Service.DiagnoseDetectorAsync("sub123", "rg1", "test-app", "LinuxMemoryDrillDown", startTime, endTime,
            interval, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Service error"));

        List<string> unparsedArgs = [
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--app", "test-app",
            "--detector-id", "LinuxMemoryDrillDown"
        ];
        if (startDateTimeString != null)
        {
            unparsedArgs.AddRange(["--start-time", startDateTimeString]);
        }
        if (endDateTimeString != null)
        {
            unparsedArgs.AddRange(["--end-time", endDateTimeString]);
        }
        if (interval != null)
        {
            unparsedArgs.AddRange(["--interval", interval]);
        }

        // Act
        var response = await ExecuteCommandAsync(unparsedArgs.ToArray());

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.Status);

        await Service.Received(1).DiagnoseDetectorAsync("sub123", "rg1", "test-app", "LinuxMemoryDrillDown",
            startTime, endTime, interval, Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }
}
