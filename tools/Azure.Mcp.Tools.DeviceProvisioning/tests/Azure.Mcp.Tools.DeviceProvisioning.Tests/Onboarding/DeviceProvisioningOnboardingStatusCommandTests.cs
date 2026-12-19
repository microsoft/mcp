// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Onboarding;
using Azure.Mcp.Tools.DeviceProvisioning.Models;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.DeviceProvisioning.Tests.Onboarding;

public sealed class DeviceProvisioningOnboardingStatusCommandTests
    : SubscriptionCommandUnitTestsBase<DeviceProvisioningOnboardingStatusCommand, IDeviceProvisioningOnboardingService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        var command = Command.GetCommand();

        Assert.Equal("status", command.Name);
        Assert.Contains("point-in-time", command.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("does not register devices", command.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public async Task ExecuteAsync_EnforcesTenDeviceBoundary(
        int count,
        bool shouldSucceed)
    {
        var registrationIds = Enumerable.Range(1, count)
            .Select(index => $"device{index}")
            .ToArray();
        if (shouldSucceed)
        {
            Service.GetOnboardingStatus(
                    Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                    Arg.Any<CancellationToken>())
                .Returns(CreateStatus(registrationIds));
        }

        var response = await ExecuteCommandAsync(
            [
                "--subscription", "sub123",
                "--resource-group", "rg1",
                "--service", "dps1",
                "--registration-ids",
                .. registrationIds
            ]);

        Assert.Equal(
            shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest,
            response.Status);
        if (!shouldSucceed)
        {
            await Service.DidNotReceive().GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task ExecuteAsync_RejectsDuplicateRegistrationIds()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device1", "DEVICE1");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("duplicate", response.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_AllowsInternalColonInRegistrationId()
    {
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(["device:01"]));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device:01");

        Assert.Equal(HttpStatusCode.OK, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsInvalidExpectedHub()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device1",
            "--expected-hub", "https://hub1.azure-devices.net/path");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("DNS hostname", response.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_OmitsRoutineAssignedDevicesByDefault()
    {
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(["device1", "device2"]));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device1", "device2");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningOnboardingStatusCommandResult);
        Assert.Null(result.Status.DeviceResults);
        Assert.False(result.FullDeviceDetailsIncluded);
        Assert.False(result.AreResultsTruncated);
    }

    [Fact]
    public async Task ExecuteAsync_KeepsExceptionalDevicesInCompactResponse()
    {
        var status = CreateStatus(["device1", "device2"]) with
        {
            OverallStatus = "inProgress",
            MissingCount = 1,
            DeviceResults =
            [
                CreateDevice("device1", "assigned"),
                CreateDevice("device2", "missing")
            ]
        };
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(status);

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device1", "device2");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningOnboardingStatusCommandResult);
        var device = Assert.Single(result.Status.DeviceResults!);
        Assert.Equal("device2", device.RegistrationId);
        Assert.Equal("missing", device.Status);
    }

    [Fact]
    public async Task ExecuteAsync_IncludesAllDeviceDetailsWhenRequested()
    {
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(["device1", "device2"]));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-ids", "device1", "device2",
            "--include-device-details", "true");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningOnboardingStatusCommandResult);
        Assert.Equal(2, result.Status.DeviceResults?.Count);
        Assert.True(result.FullDeviceDetailsIncluded);
    }

    private static OnboardingStatusResult CreateStatus(string[] registrationIds) =>
        new(
            "complete",
            "complete",
            "dps1",
            "Onboarding status: COMPLETE",
            "Active",
            "Succeeded",
            null,
            registrationIds.Length,
            registrationIds.Length,
            registrationIds.Length,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            null,
            null,
            [new("hub1.azure-devices.net", registrationIds.Length)],
            [],
            [],
            [.. registrationIds.Select(registrationId =>
                CreateDevice(registrationId, "assigned"))]);

    private static OnboardingDeviceStatusResult CreateDevice(
        string registrationId,
        string status) =>
        new(
            registrationId,
            status,
            status == "assigned" ? "hub1.azure-devices.net" : string.Empty,
            registrationId,
            status == "assigned" ? "initialAssignment" : string.Empty,
            null,
            string.Empty,
            null,
            null,
            null,
            "No action required.");
}
