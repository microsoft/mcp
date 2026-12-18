// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Extension.Commands;
using Azure.Mcp.Tools.Extension.Services;
using Azure.ResourceManager;
using Azure.ResourceManager.Models;
using Azure.ResourceManager.Resources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Services.Host;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Microsoft.Mcp.Core.Services.Time;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Extension.Tests;

public sealed class AzqrCommandTests : SubscriptionCommandUnitTestsBase<AzqrCommand, IExternalProcessService>
{
    private const string ResolvedSubscriptionId = "12345678-1234-1234-1234-123456789012";

    private readonly IAzureService _azureService;
    private readonly IAzqrCliService _azqrCliService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public AzqrCommandTests()
    {
        _azureService = Substitute.For<IAzureService>();
        _azqrCliService = Substitute.For<IAzqrCliService>();
        _dateTimeProvider = Substitute.For<IDateTimeProvider>();
        var azqrExecutablePath = Path.Combine(Path.GetTempPath(), OperatingSystem.IsWindows() ? "azqr.exe" : "azqr");
        _azqrCliService.GetSupportedExecutablePath().Returns(azqrExecutablePath);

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
        StubSubscription(ResolvedSubscriptionId);

        var expectedOutput = "Scan completed successfully";
        var reportFilePath = Path.Combine(Path.GetTempPath(), $"azqr-report-{ResolvedSubscriptionId}-{fixedDateTime:yyyyMMdd-HHmmss}");
        var xlsxReportFilePath = $"{reportFilePath}.xlsx";
        var jsonReportFilePath = $"{reportFilePath}.json";
        // Create empty files to simulate the report generation
        File.WriteAllText(xlsxReportFilePath, "");
        File.WriteAllText(jsonReportFilePath, "");

        Service.ExecuteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(new ProcessResult(0, expectedOutput, string.Empty, $"scan --subscription-id {ResolvedSubscriptionId}"));

        try
        {
            // Act
            var response = await ExecuteCommandAsync("--subscription", ResolvedSubscriptionId);

            // Assert
            Assert.NotNull(response);
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.Equal("azqr report generated successfully.", response.Message);
            await Service.Received().ExecuteAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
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

    [Fact]
    public async Task ExecuteAsync_ReturnsBadRequest_WhenResourceGroupIsNotAValidName()
    {
        // Arrange
        StubSubscription(ResolvedSubscriptionId);

        // Act - the trailing flag would otherwise be handed to azqr as its own argument
        var response = await ExecuteCommandAsync("--subscription", ResolvedSubscriptionId, "--resource-group", "rg1 --stdout");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Invalid resource group name", response.Message, StringComparison.Ordinal);
        await Service.DidNotReceive().ExecuteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_QuotesResourceGroupAndResolvedSubscriptionId()
    {
        // Arrange
        var fixedDateTime = new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc);
        _dateTimeProvider.UtcNow.Returns(fixedDateTime);
        StubSubscription(ResolvedSubscriptionId);

        string? arguments = null;
        Service.ExecuteAsync(
            Arg.Any<string>(),
            Arg.Do<string>(value => arguments = value),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(new ProcessResult(0, "ok", string.Empty, string.Empty));

        var reportFilePath = Path.Combine(Path.GetTempPath(), $"azqr-report-{ResolvedSubscriptionId}-{fixedDateTime:yyyyMMdd-HHmmss}");
        File.WriteAllText($"{reportFilePath}.xlsx", "");
        File.WriteAllText($"{reportFilePath}.json", "");

        try
        {
            // Act
            var response = await ExecuteCommandAsync("--subscription", ResolvedSubscriptionId, "--resource-group", "rg(prod)");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.NotNull(arguments);
            Assert.Contains($"--subscription-id \"{ResolvedSubscriptionId}\"", arguments, StringComparison.Ordinal);
            Assert.Contains("--resource-group \"rg(prod)\"", arguments, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists($"{reportFilePath}.xlsx"))
            {
                File.Delete($"{reportFilePath}.xlsx");
            }
            if (File.Exists($"{reportFilePath}.json"))
            {
                File.Delete($"{reportFilePath}.json");
            }
        }
    }

    [Fact]
    public async Task ExecuteAsync_UsesResolvedSubscriptionIdForReportName()
    {
        // Arrange
        var fixedDateTime = new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc);
        _dateTimeProvider.UtcNow.Returns(fixedDateTime);
        StubSubscription(ResolvedSubscriptionId);

        Service.ExecuteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(new ProcessResult(0, "ok", string.Empty, string.Empty));

        var reportFilePath = Path.Combine(Path.GetTempPath(), $"azqr-report-{ResolvedSubscriptionId}-{fixedDateTime:yyyyMMdd-HHmmss}");
        File.WriteAllText($"{reportFilePath}.xlsx", "");
        File.WriteAllText($"{reportFilePath}.json", "");

        try
        {
            // Act - a display name is resolved to an ID before the report name is built
            var response = await ExecuteCommandAsync("--subscription", "My Subscription");

            // Assert
            var result = ValidateAndDeserializeResponse(response, ExtensionJsonContext.Default.AzqrReportResult);
            Assert.Equal($"{reportFilePath}.xlsx", result.XlsxReportPath);
            Assert.Equal($"{reportFilePath}.json", result.JsonReportPath);
        }
        finally
        {
            if (File.Exists($"{reportFilePath}.xlsx"))
            {
                File.Delete($"{reportFilePath}.xlsx");
            }
            if (File.Exists($"{reportFilePath}.json"))
            {
                File.Delete($"{reportFilePath}.json");
            }
        }
    }

    private void StubSubscription(string resolvedSubscriptionId)
    {
        var subscription = Substitute.For<SubscriptionResource>();
        subscription.Data.Returns(ResourceManagerModelFactory.SubscriptionData(subscriptionId: resolvedSubscriptionId));
        _azureService
            .GetSubscription(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(subscription);
    }
}
