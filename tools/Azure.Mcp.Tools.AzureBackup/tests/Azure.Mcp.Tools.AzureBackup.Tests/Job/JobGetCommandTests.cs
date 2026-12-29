// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.Job;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Job;

public class JobGetCommandTests : SubscriptionCommandUnitTestsBase<JobGetCommand, IAzureBackupService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Fact]
    public async Task ExecuteAsync_ListsJobs_WhenNoJobSpecified()
    {
        // Arrange
        var subscription = "sub123";
        var vault = "myVault";
        var resourceGroup = "myRg";
        var expectedJobs = new List<BackupJobInfo>
        {
            new("id1", "job1", "rsv", "Backup", "Completed", DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1), "AzureIaasVM", "vm1"),
            new("id2", "job2", "rsv", "Restore", "InProgress", DateTimeOffset.UtcNow.AddMinutes(-30), null, "SQLDataBase", "sql1")
        };

        Service.ListJobsAsync(
            Arg.Is(vault),
            Arg.Is(resourceGroup),
            Arg.Is(subscription),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedJobs);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", subscription,
            "--vault", vault,
            "--resource-group", resourceGroup);

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.JobGetCommandResult);

        Assert.Equal(2, result.Jobs.Count);
        Assert.Equal("job1", result.Jobs[0].Name);
    }

    [Fact]
    public async Task ExecuteAsync_GetsSingleJob_WhenJobSpecified()
    {
        // Arrange
        var subscription = "sub123";
        var vault = "myVault";
        var resourceGroup = "myRg";
        var jobId = "job1";
        var expectedJob = new BackupJobInfo("id1", jobId, "rsv", "Backup", "Completed", DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1), "AzureIaasVM", "vm1");

        Service.GetJobAsync(
            Arg.Is(vault),
            Arg.Is(resourceGroup),
            Arg.Is(subscription),
            Arg.Is(jobId),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedJob);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", subscription,
            "--vault", vault,
            "--resource-group", resourceGroup,
            "--job", jobId);

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.JobGetCommandResult);

        Assert.Single(result.Jobs);
        Assert.Equal(jobId, result.Jobs[0].Name);
    }

    [Fact]
    public async Task ExecuteAsync_GetsSingleJob_ReturnsFailureDiagnostics()
    {
        // Arrange
        var expectedJob = new BackupJobInfo(
            "id1", "job1", "rsv", "Backup", "Failed", DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1), null, "vm1",
            ErrorDetails: [new BackupJobErrorInfo("400211", "UserErrorRequestDisallowedByPolicy", "Snapshot creation was blocked by policy.", ["Remove the policy assignment."])],
            DynamicErrorMessage: "Policy assignment 'deny-snapshots' disallowed the request.",
            FailedTasks: [new BackupJobTaskInfo("Take Snapshot", "Failed")]);

        Service.GetJobAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("job1"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expectedJob);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--job", "job1");

        // Assert
        var job = Assert.Single(ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.JobGetCommandResult).Jobs);
        var error = Assert.Single(job.ErrorDetails!);
        Assert.Equal("400211", error.ErrorCode);
        Assert.Equal("UserErrorRequestDisallowedByPolicy", error.ErrorTitle);
        Assert.Equal("Snapshot creation was blocked by policy.", error.ErrorString);
        Assert.Equal(["Remove the policy assignment."], error.Recommendations);
        Assert.Equal("Policy assignment 'deny-snapshots' disallowed the request.", job.DynamicErrorMessage);
        Assert.Equal("Take Snapshot", Assert.Single(job.FailedTasks!).Name);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoJobsExist()
    {
        // Arrange
        Service.ListJobsAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.JobGetCommandResult);

        Assert.Empty(result.Jobs);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesException()
    {
        // Arrange
        Service.ListJobsAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ExecuteAsync_VaultDetectionDenied_ReturnsAzureAuthStatus(HttpStatusCode status)
    {
        // The service wraps the denied vault-type probe; the command must report its 401/403, not a 500.
        Service.ListJobsAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new UnauthorizedAccessException(
                "Authorization failed for vault 'v'.",
                new RequestFailedException((int)status, "denied")));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg");

        Assert.Equal(status, response.Status);
        Assert.Contains("Authorization failed", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesNotFound()
    {
        // Arrange
        Service.GetJobAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("nonexistent"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.NotFound, "Job not found"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--job", "nonexistent");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("not found", response.Message.ToLower());
    }

    [Theory]
    [InlineData("--subscription sub --vault v --resource-group rg", true)]
    [InlineData("--subscription sub --vault v --resource-group rg --job j1", true)]
    [InlineData("--subscription sub", false)] // Missing vault and resource-group
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.ListJobsAsync(
                Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns([]);

            Service.GetJobAsync(
                Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is("j1"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(new BackupJobInfo("id", "j1", "rsv", "Backup", "Completed", null, null, "VM", "vm1"));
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

    [Theory]
    [InlineData("/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/otherRg/providers/Microsoft.RecoveryServices/vaults/v/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc", "resource group")]
    [InlineData("/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/otherVault/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc", "vault")]
    [InlineData("/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm1", "--job must be")]
    [InlineData("a/b/c", "--job must be")]
    [InlineData("   ", "--job must be")]
    public async Task ExecuteAsync_RejectsMalformedJob_New6(string job, string expectedMessage)
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--job", job);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains(expectedMessage, response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_JobIdMismatchingEveryOption_ReportsAllErrorsWithSafeTelemetry_New6()
    {
        const string jobId = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/otherRg/providers/Microsoft.RecoveryServices/vaults/otherVault/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc";

        var response = await ExecuteCommandAsync(
            "--subscription", "11111111-1111-1111-1111-111111111111",
            "--vault", "v",
            "--resource-group", "rg",
            "--vault-type", "dpp",
            "--job", jobId);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--subscription", response.Message);
        Assert.Contains("--resource-group", response.Message);
        Assert.Contains("--vault '", response.Message);
        Assert.Contains("--vault-type", response.Message);
        Assert.DoesNotContain("otherVault", response.TelemetryFailureMessage);
        Assert.DoesNotContain("otherRg", response.TelemetryFailureMessage);
        Assert.Contains(BackupJobIdParser.VaultMismatchTelemetryMessage, response.TelemetryFailureMessage);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_RejectsJobIdFromOtherSubscription_New6()
    {
        const string jobId = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/v/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc";

        var response = await ExecuteCommandAsync(
            "--subscription", "11111111-1111-1111-1111-111111111111",
            "--vault", "v",
            "--resource-group", "rg",
            "--job", jobId);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--subscription", response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_AcceptsFullArmJobId_New6()
    {
        const string jobId = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/v/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc";
        Service.GetJobAsync(
            Arg.Is("v"), Arg.Is("rg"), Arg.Is("sub"), Arg.Is(jobId), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new BackupJobInfo(jobId, "9f1c2a3b-0000-4000-8000-123456789abc", "rsv", "Backup", "Completed", null, null, "VM", "vm1"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--job", jobId);

        Assert.Equal(HttpStatusCode.OK, response.Status);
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
        Assert.Contains(options, o => o.Name == "--job");
    }
}
