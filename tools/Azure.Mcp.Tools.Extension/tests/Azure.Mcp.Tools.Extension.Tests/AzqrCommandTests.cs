// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.RegularExpressions;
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
    private const string SubscriptionId = "12345678-1234-1234-1234-123456789012";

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

        const string subscriptionName = "Production subscription";
        const string resourceGroup = "rg-one(prod)";
        SetUpSubscription(subscriptionName);
        var arguments = SetUpScanThatWritesReports();

        try
        {
            // Act
            var response = await ExecuteCommandAsync(
                "--subscription", subscriptionName,
                "--resource-group", resourceGroup);

            // Assert
            var result = ValidateAndDeserializeResponse(response, ExtensionJsonContext.Default.AzqrReportResult);
            Assert.Equal("azqr report generated successfully.", response.Message);
            var reportPrefix = Path.Combine(Path.GetTempPath(), $"azqr-report-{SubscriptionId}-{fixedDateTime:yyyyMMdd-HHmmss}-");
            Assert.Matches(
                $"^scan --subscription-id {SubscriptionId} --resource-group \"{Regex.Escape(resourceGroup)}\" --output-name \"{Regex.Escape(reportPrefix)}[0-9a-f]{{32}}\" --json$",
                Assert.Single(arguments));
            var outputName = GetOutputName(arguments[0]);
            Assert.Equal($"{outputName}.xlsx", result.XlsxReportPath);
            Assert.Equal($"{outputName}.json", result.JsonReportPath);
            await Service.Received(1).ExecuteAsync(
                _azqrExecutablePath,
                Arg.Any<string>(),
                Arg.Any<IDictionary<string, string>?>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            DeleteReports(arguments);
        }
    }

    [Fact]
    public async Task ExecuteAsync_UsesDistinctReportPaths_ForIdenticalScansInSameSecond()
    {
        _dateTimeProvider.UtcNow.Returns(new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc));
        SetUpSubscription(SubscriptionId);
        var arguments = SetUpScanThatWritesReports();

        try
        {
            var first = ValidateAndDeserializeResponse(
                await ExecuteCommandAsync("--subscription", SubscriptionId),
                ExtensionJsonContext.Default.AzqrReportResult);
            var second = ValidateAndDeserializeResponse(
                await ExecuteCommandAsync("--subscription", SubscriptionId),
                ExtensionJsonContext.Default.AzqrReportResult);

            Assert.Equal(2, arguments.Count);
            Assert.All(arguments, commandArguments => Assert.DoesNotContain("--resource-group", commandArguments));
            Assert.NotEqual(first.JsonReportPath, second.JsonReportPath);
            Assert.NotEqual(first.XlsxReportPath, second.XlsxReportPath);
        }
        finally
        {
            DeleteReports(arguments);
        }
    }

    [Theory]
    [InlineData("资源组")]
    [InlineData("\U00020000rg")]
    [InlineData("rg_(test).v2-1")]
    public async Task ExecuteAsync_AcceptsValidResourceGroupNames(string resourceGroup)
    {
        _dateTimeProvider.UtcNow.Returns(new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc));
        SetUpSubscription(SubscriptionId);
        var arguments = SetUpScanThatWritesReports();

        try
        {
            var response = await ExecuteCommandAsync(
                "--subscription", SubscriptionId,
                "--resource-group", resourceGroup);

            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.Contains($" --resource-group \"{resourceGroup}\" ", Assert.Single(arguments));
        }
        finally
        {
            DeleteReports(arguments);
        }
    }

    [Fact]
    public async Task ExecuteAsync_CountsResourceGroupLengthInRunes()
    {
        // 90 supplementary-plane letters are 90 characters for Azure but 180 UTF-16 code units.
        var resourceGroup = string.Concat(Enumerable.Repeat("\U00020000", 90));
        _dateTimeProvider.UtcNow.Returns(new DateTime(2024, 1, 15, 10, 30, 45, DateTimeKind.Utc));
        SetUpSubscription(SubscriptionId);
        var arguments = SetUpScanThatWritesReports();

        try
        {
            var response = await ExecuteCommandAsync(
                "--subscription", SubscriptionId,
                "--resource-group", resourceGroup);

            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.Single(arguments);
        }
        finally
        {
            DeleteReports(arguments);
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

    private void SetUpSubscription(string subscription)
    {
        var subscriptionResource = Substitute.For<SubscriptionResource>();
        subscriptionResource.Data.Returns(ResourceManagerModelFactory.SubscriptionData(subscriptionId: SubscriptionId));
        _azureService.GetSubscription(subscription, null, Arg.Any<CancellationToken>()).Returns(subscriptionResource);
    }

    // Simulates azqr by writing both report files at the --output-name it receives and records each argument string.
    private List<string> SetUpScanThatWritesReports()
    {
        var arguments = new List<string>();
        Service.ExecuteAsync(
            _azqrExecutablePath,
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var commandArguments = call.ArgAt<string>(1);
                var outputName = GetOutputName(commandArguments);
                arguments.Add(commandArguments);
                File.WriteAllText($"{outputName}.xlsx", "");
                File.WriteAllText($"{outputName}.json", "");
                return new ProcessResult(0, "Scan completed successfully", string.Empty, commandArguments);
            });
        return arguments;
    }

    // Throws rather than returning a relative or empty path so a format change can't write or delete files elsewhere.
    private static string GetOutputName(string commandArguments)
    {
        var match = Regex.Match(commandArguments, "--output-name \"([^\"]+)\"");
        if (!match.Success || !Path.IsPathFullyQualified(match.Groups[1].Value))
        {
            throw new InvalidOperationException("Expected a quoted, absolute --output-name argument.");
        }

        return match.Groups[1].Value;
    }

    private static void DeleteReports(IEnumerable<string> arguments)
    {
        foreach (var outputName in arguments.Select(GetOutputName))
        {
            File.Delete($"{outputName}.xlsx");
            File.Delete($"{outputName}.json");
        }
    }
}
