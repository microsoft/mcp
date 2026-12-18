// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.Container;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Container;

public class ContainerRegisterCommandTests : SubscriptionCommandUnitTestsBase<ContainerRegisterCommand, IAzureBackupService>
{
    private static ContainerRegisterResult SampleResult(bool alreadyRegistered = false) => new(
        Status: "Registered",
        Container: new RegisteredContainerInfo(
            Name: "StorageContainer;Storage;rg;storage",
            FriendlyName: "storage",
            BackupManagementType: "AzureStorage",
            RegistrationStatus: "Registered",
            HealthStatus: "Healthy",
            SourceResourceId: "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/storage"),
        AlreadyRegistered: alreadyRegistered,
        Message: "done");

    private static ContainerRegisterResult SampleVmResult(bool alreadyRegistered = false) => new(
        Status: "Registered",
        Container: new RegisteredContainerInfo(
            Name: "VMAppContainer;Compute;rg;sqlvm",
            FriendlyName: "sqlvm",
            BackupManagementType: "AzureWorkload",
            RegistrationStatus: "Registered",
            HealthStatus: "Healthy",
            SourceResourceId: "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/sqlvm"),
        AlreadyRegistered: alreadyRegistered,
        Message: "done");

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("register", CommandDefinition.Name);
        Assert.Equal(ToolOperationPlane.Control, Command.Metadata.OperationPlane);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Fact]
    public void BindOptions_BindsOptionsCorrectly()
    {
        var options = CommandDefinition.Options;

        Assert.Contains(options, o => o.Name == "--subscription");
        Assert.Contains(options, o => o.Name == "--resource-group");
        Assert.Contains(options, o => o.Name == "--vault");
        Assert.Contains(options, o => o.Name == "--storage-account");
        Assert.Contains(options, o => o.Name == "--vm");
        Assert.Contains(options, o => o.Name == "--workload-type");
        Assert.Contains(options, o => o.Name == "--acquire-lock");
    }

    [Fact]
    public async Task ExecuteAsync_Registers_WithLockAcquiredByDefault()
    {
        Service.RegisterContainerAsync(
            "v", "rg", "sub", "storage", Arg.Is<string?>(x => x == null), Arg.Is<string?>(x => x == null), true, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(SampleResult());

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.ContainerRegisterCommandResult);
        Assert.Equal("Registered", result.Registration.Status);
        Assert.False(result.Registration.AlreadyRegistered);
        Assert.Equal("storage", result.Registration.Container.FriendlyName);

        await Service.Received(1).RegisterContainerAsync(
            "v", "rg", "sub", "storage", Arg.Is<string?>(x => x == null), Arg.Is<string?>(x => x == null), true, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_PassesAcquireLockFalse_WhenSpecified()
    {
        Service.RegisterContainerAsync(
            "v", "rg", "sub", "storage", Arg.Is<string?>(x => x == null), Arg.Is<string?>(x => x == null), false, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(SampleResult());

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--storage-account", "storage",
            "--acquire-lock", "false");

        Assert.Equal(HttpStatusCode.OK, response.Status);

        await Service.Received(1).RegisterContainerAsync(
            "v", "rg", "sub", "storage", Arg.Is<string?>(x => x == null), Arg.Is<string?>(x => x == null), false, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RegistersVm_PassesVmAndWorkloadType()
    {
        Service.RegisterContainerAsync(
            "v", "rg", "sub", Arg.Is<string?>(x => x == null), "sqlvm", "SQL", true, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(SampleVmResult());

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--vm", "sqlvm",
            "--workload-type", "SQL");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.ContainerRegisterCommandResult);
        Assert.False(result.Registration.AlreadyRegistered);
        Assert.Equal("AzureWorkload", result.Registration.Container.BackupManagementType);
        Assert.Equal("VMAppContainer;Compute;rg;sqlvm", result.Registration.Container.Name);

        await Service.Received(1).RegisterContainerAsync(
            "v", "rg", "sub", Arg.Is<string?>(x => x == null), "sqlvm", "SQL", true, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_VmAlreadyRegistered_ReturnsAlreadyRegistered()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(SampleVmResult(alreadyRegistered: true));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--vm", "sqlvm", "--workload-type", "SQL");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.ContainerRegisterCommandResult);
        Assert.True(result.Registration.AlreadyRegistered);
    }

    [Fact]
    public async Task ExecuteAsync_VmWithoutWorkloadType_ListsSupportedTypesFromRegistry()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--vm", "sqlvm");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--workload-type", response.Message);
        Assert.All(RsvDatasourceRegistry.ContainerRegistrationTypeNames, name => Assert.Contains(name, response.Message));
        await Service.DidNotReceiveWithAnyArgs().RegisterContainerAsync(default!, default!, default!, default, default, default, default, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsAlreadyRegistered_WhenIdempotent()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(SampleResult(alreadyRegistered: true));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.ContainerRegisterCommandResult);
        Assert.True(result.Registration.AlreadyRegistered);
    }

    [Theory]
    [InlineData("--subscription sub --vault v --resource-group rg --storage-account storage", true)]
    [InlineData("--subscription sub --vault v --resource-group rg", false)]     // missing storage-account
    [InlineData("--subscription sub --vault v --storage-account storage", false)] // missing resource-group
    [InlineData("--subscription sub --resource-group rg --storage-account storage", false)] // missing vault
    [InlineData("--vault v --resource-group rg --storage-account storage", false)] // missing subscription
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type SQL", true)]
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type mssql", true)] // registry alias
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type SAPHANA", false)] // not enabled for --vm yet
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type SAPASE", false)] // not enabled for --vm yet
    [InlineData("--subscription 22222222-2222-2222-2222-222222222222 --vault v --resource-group rg --vm /subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/vm-rg/providers/Microsoft.Compute/virtualMachines/sqlvm --workload-type SQL", true)]
    [InlineData("--subscription 33333333-3333-3333-3333-333333333333 --vault v --resource-group rg --vm /subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/vm-rg/providers/Microsoft.Compute/virtualMachines/sqlvm --workload-type SQL", false)] // VM in another subscription
    [InlineData("--subscription sub --vault v --resource-group rg --storage-account storage --vm sqlvm --workload-type SQL", false)] // both sources
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm", false)] // missing workload-type
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type VM", false)] // no container registration
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type AzureFileShare", false)] // no container registration
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type unknown", false)]
    [InlineData("--subscription sub --vault v --resource-group rg --storage-account storage --workload-type SQL", false)] // workload-type without vm
    [InlineData("--subscription sub --vault v --resource-group rg --vm sqlvm --workload-type SQL --acquire-lock false", false)] // lock is storage-only
    [InlineData("--subscription sub --vault v --resource-group rg --vm /subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/sa --workload-type SQL", false)] // not a VM
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.RegisterContainerAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(SampleResult());
        }

        var response = await ExecuteCommandAsync(args);

        Assert.True(
            (shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest) == response.Status,
            $"Unexpected status {response.Status}: {response.Message}");
    }

    [Fact]
    public async Task ExecuteAsync_Maps_Forbidden_To_403()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(status: 403, message: "AuthorizationFailed"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
        Assert.Contains("Backup Contributor", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Maps_Conflict_To_409()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(status: 409, message: "Conflict"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        Assert.Contains("already registered", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Maps_NotFound_To_404()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(status: 404, message: "NotFound"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("not found", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Maps_ArgumentException_To_400()
    {
        Service.RegisterContainerAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ArgumentException("Container registration is only supported for Recovery Services (RSV) vaults."));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub", "--vault", "v", "--resource-group", "rg", "--storage-account", "storage");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Recovery Services", response.Message);
    }
}
