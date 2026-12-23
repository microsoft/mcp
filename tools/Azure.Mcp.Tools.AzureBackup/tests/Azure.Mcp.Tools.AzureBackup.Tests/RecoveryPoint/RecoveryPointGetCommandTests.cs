// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.RecoveryPoint;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.RecoveryPoint;

public class RecoveryPointGetCommandTests : SubscriptionCommandUnitTestsBase<RecoveryPointGetCommand, IAzureBackupService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Theory]
    [InlineData("rsv")]
    [InlineData("dpp")]
    public async Task ExecuteAsync_ListsRecoveryPoints_WhenNoRpSpecified(string vaultType)
    {
        // Arrange
        var subscription = "sub123";
        var vault = "myVault";
        var resourceGroup = "myRg";
        var protectedItem = "vm1";
        var expectedPoints = new List<RecoveryPointInfo>
        {
            new("rp1", "rp1", vaultType, DateTimeOffset.UtcNow.AddDays(-1), "Full"),
            new("rp2", "rp2", vaultType, DateTimeOffset.UtcNow.AddDays(-2), "Incremental")
        };

        Service.ListRecoveryPointsAsync(
            Arg.Is(vault),
            Arg.Is(resourceGroup),
            Arg.Is(subscription),
            Arg.Is(protectedItem),
            Arg.Is(vaultType),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedPoints);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", subscription,
            "--vault", vault,
            "--vault-type", vaultType,
            "--resource-group", resourceGroup,
            "--protected-item", protectedItem);

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.RecoveryPointGetCommandResult);

        Assert.Single(JsonSerializer.SerializeToElement(response.Results).EnumerateObject());
        Assert.Equal(2, result.RecoveryPoints.Count);
        Assert.Equal("rp1", result.RecoveryPoints[0].Name);
        Assert.Equal(vaultType, result.RecoveryPoints[0].VaultType);
    }

    [Fact]
    public async Task ExecuteAsync_GetsSingleRecoveryPoint_WhenRpSpecified()
    {
        // Arrange
        var subscription = "sub123";
        var vault = "myVault";
        var resourceGroup = "myRg";
        var protectedItem = "vm1";
        var rpId = "rp1";

        Service.GetRecoveryPointAsync(
            Arg.Is(vault),
            Arg.Is(resourceGroup),
            Arg.Is(subscription),
            Arg.Is(protectedItem),
            Arg.Is(rpId),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(new RecoveryPointInfo("rp1", rpId, "rsv", DateTimeOffset.UtcNow.AddDays(-1), "Full"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", subscription,
            "--vault", vault,
            "--resource-group", resourceGroup,
            "--protected-item", protectedItem,
            "--recovery-point", rpId);

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.RecoveryPointGetCommandResult);

        Assert.Single(JsonSerializer.SerializeToElement(response.Results).EnumerateObject());
        Assert.Single(result.RecoveryPoints);
        Assert.Equal(rpId, result.RecoveryPoints[0].Name);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoRecoveryPointsExist()
    {
        // Arrange
        Service.ListRecoveryPointsAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("item"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--protected-item", "item");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.RecoveryPointGetCommandResult);

        Assert.Empty(result.RecoveryPoints);
        Assert.Equal("""{"recoveryPoints":[]}""", JsonSerializer.Serialize(response.Results));
    }

    [Theory]
    [InlineData(new[] { 1, 0, 3 }, new[] { "rp1", "rp3" }, 1, false)]
    [InlineData(new[] { 1, 0, 0, 0, 99 }, new[] { "rp1" }, 3, true)]
    [InlineData(new[] { 0, 0, 3, 0, 0, 6 }, new[] { "rp3", "rp6" }, 4, false)]
    public async Task ExecuteAsync_IncompleteRsvList_ReportsObservedFailures(
        int[] items, string[] expectedNames, int failureCount, bool stoppedEarly)
    {
        var response = await ListRsvPointsAsync(items);

        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.RecoveryPointGetCommandResult);
        Assert.Equal(expectedNames, result.RecoveryPoints.Select(point => point.Name));

        var json = JsonSerializer.SerializeToElement(response.Results);
        Assert.False(json.GetProperty("isComplete").GetBoolean());
        Assert.Equal(failureCount, json.GetProperty("formatFailureCount").GetInt32());
        Assert.Equal(stoppedEarly, json.GetProperty("stoppedEarly").GetBoolean());
        Assert.Equal("RecoveryPointEnumerationIncomplete", json.GetProperty("warningCode").GetString());
        Assert.Contains("newest and oldest", json.GetProperty("warning").GetString());
        Assert.DoesNotContain("private payload", json.GetRawText());
    }

    [Theory]
    [InlineData(new[] { 0 }, false)]
    [InlineData(new[] { 0, 0, 0, 99 }, true)]
    public async Task ExecuteAsync_NoReadableRsvPoints_ReturnsError(int[] items, bool stoppedEarly)
    {
        var response = await ListRsvPointsAsync(items);

        Assert.Equal(HttpStatusCode.BadGateway, response.Status);
        Assert.StartsWith("RecoveryPointEnumerationIncomplete", response.Message);
        Assert.Equal(stoppedEarly, response.Message.Contains("stopped early", StringComparison.Ordinal));
        Assert.Equal("RecoveryPointEnumerationIncomplete", response.TelemetryFailureMessage);
        Assert.DoesNotContain("private payload", response.Message);
        Assert.Null(response.Results);
    }

    private async Task<CommandResponse> ListRsvPointsAsync(int[] items)
    {
        var points = await RsvBackupOperations.EnumerateTolerantAsync(
            items.ToAsyncEnumerable(),
            static item => item == 0
                ? throw new FormatException("private payload")
                : new RecoveryPointInfo(null, $"rp{item}", "rsv", null, "Full"),
            CancellationToken.None);

        Service.ListRecoveryPointsAsync(
            "v", "rg", "sub", "item", "rsv", Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(points);

        return await ExecuteCommandAsync("--subscription sub --vault v --vault-type rsv --resource-group rg --protected-item item");
    }

    [Fact]
    public async Task ExecuteAsync_HandlesException()
    {
        // Arrange
        Service.ListRecoveryPointsAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("item"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--protected-item", "item");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesNotFound()
    {
        // Arrange
        Service.GetRecoveryPointAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("item"), Arg.Is("nonexistent"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.NotFound, "Recovery point not found"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--protected-item", "item",
            "--recovery-point", "nonexistent");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("not found", response.Message.ToLower());
    }

    [Theory]
    [InlineData("--subscription sub --vault v --resource-group rg --protected-item item", true)]
    [InlineData("--subscription sub --vault v --resource-group rg --protected-item item --recovery-point rp1", true)]
    [InlineData("--subscription sub --vault v --resource-group rg", false)] // Missing protected-item
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.ListRecoveryPointsAsync(
                Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("item"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns([]);

            Service.GetRecoveryPointAsync(
                Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("item"), Arg.Is("rp1"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(new RecoveryPointInfo("rp1", "rp1", "rsv", DateTimeOffset.UtcNow, "Full"));
        }

        // Act
        var response = await ExecuteCommandAsync(args);

        // Assert
        if (shouldSucceed)
        {
            Assert.Equal(HttpStatusCode.OK, response.Status);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        }
    }

    [Fact]
    public void BindOptions_BindsOptionsCorrectly()
    {
        // Arrange & Act
        var options = CommandDefinition.Options;

        // Assert
        Assert.Contains(options, o => o.Name == "--subscription");
        Assert.Contains(options, o => o.Name == "--resource-group");
        Assert.Contains(options, o => o.Name == "--vault");
        Assert.Contains(options, o => o.Name == "--vault-type");
        Assert.Contains(options, o => o.Name == "--protected-item");
        Assert.Contains(options, o => o.Name == "--container");
        Assert.Contains(options, o => o.Name == "--recovery-point");
    }
}
