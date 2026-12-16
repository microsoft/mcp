// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Extension.Commands;
using Azure.Mcp.Tools.Extension.Services;
using Azure.ResourceManager.Models;
using Azure.ResourceManager.Resources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Microsoft.Mcp.Core.Services.Time;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Extension.Tests;

public sealed class AzqrCommandTests : SubscriptionCommandUnitTestsBase<AzqrCommand, IExternalProcessService>
{
    private readonly IAzureService _azureService;
    private readonly IAzqrCliService _azqrCliService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly string _azqrExecutablePath;

    public AzqrCommandTests()
    {
        _azureService = Substitute.For<IAzureService>();
        _azqrCliService = Substitute.For<IAzqrCliService>();
        _dateTimeProvider = Substitute.For<IDateTimeProvider>();
        _azqrExecutablePath = Path.Combine(Path.GetTempPath(), OperatingSystem.IsWindows() ? "azqr.exe" : "azqr");
        _azqrCliService.GetSupportedExecutablePath().Returns(_azqrExecutablePath);

        Services.AddSingleton(_azureService);
        Services.AddSingleton(_azqrCliService);
        Services.AddSingleton(_dateTimeProvider);
    }

    [Fact]
    public void Metadata_RequiresLocalExecution()
    {
        Assert.True(Command.Metadata.LocalRequired);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsSuccessResult_WhenScanSucceeds()
    {
        // Arrange
        var fixedDateTime = new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc);
        _dateTimeProvider.UtcNow.Returns(fixedDateTime);

        var mockSubscriptionId = "12345678-1234-1234-1234-123456789012";
        const string subscriptionName = "Production subscription";
        const string resourceGroup = "rg-one(prod)";
        var subscription = Substitute.For<SubscriptionResource>();
        subscription.Data.Returns(ResourceManagerModelFactory.SubscriptionData(subscriptionId: mockSubscriptionId));
        _azureService.GetSubscription(subscriptionName, null, Arg.Any<CancellationToken>()).Returns(subscription);

        var expectedOutput = "Scan completed successfully";
        var reportFilePath = Path.Combine(Path.GetTempPath(), $"azqr-report-{mockSubscriptionId}-{fixedDateTime:yyyyMMdd-HHmmss}");
        var xlsxReportFilePath = $"{reportFilePath}.xlsx";
        var jsonReportFilePath = $"{reportFilePath}.json";
        // Create empty files to simulate the report generation
        File.WriteAllText(xlsxReportFilePath, "");
        File.WriteAllText(jsonReportFilePath, "");

        Service.ExecuteAsync(
            _azqrExecutablePath,
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(new ProcessResult(0, expectedOutput, string.Empty, $"scan --subscription-id {mockSubscriptionId}"));

        try
        {
            // Act
            var response = await ExecuteCommandAsync(
                "--subscription", subscriptionName,
                "--resource-group", resourceGroup);

            // Assert
            Assert.NotNull(response);
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.Equal("azqr report generated successfully.", response.Message);
            var expectedArguments = $"scan --subscription-id {mockSubscriptionId} --resource-group \"{resourceGroup}\" --output-name \"{reportFilePath}\" --json";
            await Service.Received(1).ExecuteAsync(
                _azqrExecutablePath,
                expectedArguments,
                Arg.Any<IDictionary<string, string>?>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            // Cleanup
            if (File.Exists(xlsxReportFilePath))
            {
                File.Delete(xlsxReportFilePath);
            }
            if (File.Exists(jsonReportFilePath))
            {
                File.Delete(jsonReportFilePath);
            }
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsBadRequest_WhenMissingSubscriptionArgument()
    {
        // Arrange & Act
        var response = await ExecuteCommandAsync("");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Theory]
    [InlineData("rg1 --stdout")]
    [InlineData("rg1/../rg2")]
    [InlineData("rg1\"")]
    [InlineData("rg1.")]
    public async Task ExecuteAsync_ReturnsBadRequest_WhenResourceGroupIsInvalid(string resourceGroup)
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", resourceGroup);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal(
            "--resource-group must be a valid Azure resource group name (1-90 characters; letters, digits, _, (, ), -, and ., not ending in .).",
            response.Message);
        Assert.Equal(response.Message, response.TelemetryFailureMessage);
        await Service.DidNotReceive().ExecuteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsBadRequest_WhenResourceGroupExceedsMaximumLength()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", new string('a', 91));

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().ExecuteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }
}
