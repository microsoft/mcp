// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Device;
using Azure.Mcp.Tools.DeviceProvisioning.Models;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.DeviceProvisioning.Tests.Device;

public sealed class DeviceProvisioningDeviceDiagnoseCommandTests
    : SubscriptionCommandUnitTestsBase<DeviceProvisioningDeviceDiagnoseCommand, IDeviceProvisioningOnboardingService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        var command = Command.GetCommand();

        Assert.Equal("diagnose", command.Name);
        Assert.Contains("one device", command.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("read-only", command.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_DiagnosesFailedRegistration()
    {
        DeviceProvisioningOnboardingStatusRequest? capturedRequest = null;
        Service.GetOnboardingStatus(
                Arg.Do<DeviceProvisioningOnboardingStatusRequest>(request =>
                    capturedRequest = request),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(
                CreateDevice(
                    "device1",
                    "failed",
                    errorCode: 401002,
                    errorMessage: "Invalid certificate.")));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-hub", "hub1.azure-devices.net");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningDeviceDiagnoseCommandResult);
        Assert.NotNull(capturedRequest);
        Assert.Equal(["device1"], capturedRequest.RegistrationIds);
        Assert.Equal("hub1.azure-devices.net", capturedRequest.ExpectedHub);
        Assert.Equal("failed", result.Diagnosis.Diagnosis);
        Assert.Equal(
            "authenticationOrAttestation",
            result.Diagnosis.DiagnosticCategory);
        Assert.Contains(
            result.Diagnosis.RecommendedActions,
            action => action.Contains(
                "Run onboarding validation",
                StringComparison.Ordinal));
        Assert.False(result.AreResultsTruncated);
    }

    [Fact]
    public async Task ExecuteAsync_AssessesExpectedEnrollmentAndObservations()
    {
        DeviceProvisioningOnboardingValidationRequest? validationRequest = null;
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(
                CreateDevice(
                    "device1",
                    "failed",
                    errorCode: 504000,
                    errorMessage:
                    "Downstream timeout. trackingId=abc12345-G2")));
        Service.ValidateOnboarding(
                Arg.Do<DeviceProvisioningOnboardingValidationRequest>(
                    request => validationRequest = request),
                Arg.Any<CancellationToken>())
            .Returns(CreateValidation());

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-hub", "hub1.azure-devices.net",
            "--expected-journey", "reconnect",
            "--expected-enrollment-group-id", "group1",
            "--observed-attempt-count", "5",
            "--first-observed-attempt-utc", "2026-12-08T21:00:00Z",
            "--last-observed-attempt-utc", "2026-12-08T21:10:00Z",
            "--observed-device-error",
            "requestId=req-12345678");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningDeviceDiagnoseCommandResult);
        Assert.NotNull(validationRequest);
        Assert.Equal("group1", validationRequest.EnrollmentGroupId);
        Assert.False(validationRequest.IncludeRegistrationState);
        Assert.Equal("reconnect", result.Diagnosis.ExpectedJourney);
        Assert.Equal(5, result.Diagnosis.RetryObservations?.ObservedAttemptCount);
        Assert.Equal(
            "ready",
            result.Diagnosis.ExpectedEnrollmentAssessment?
                .ConfigurationReadiness);
        Assert.False(
            result.Diagnosis.ExpectedEnrollmentAssessment?
                .AuthoritativeMatchEstablished);
        Assert.Equal(
            ["abc12345-G2", "req-12345678"],
            result.Diagnosis.ObservedCorrelationIds);
        Assert.Contains(
            result.Diagnosis.RecommendedActions,
            action => action.Contains(
                "conflicts with stored state",
                StringComparison.Ordinal));
        Assert.DoesNotContain(
            result.Diagnosis.RecommendedActions,
            action => action.Contains(
                "Do not initiate DPS reprovisioning",
                StringComparison.Ordinal));
        Assert.Equal("low", result.Diagnosis.EvidenceConfidence);
    }

    [Fact]
    public async Task ExecuteAsync_NormalizesBlankExpectedEnrollmentId()
    {
        DeviceProvisioningOnboardingValidationRequest? validationRequest = null;
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(CreateDevice("device1", "missing")));
        Service.ValidateOnboarding(
                Arg.Do<DeviceProvisioningOnboardingValidationRequest>(
                    request => validationRequest = request),
                Arg.Any<CancellationToken>())
            .Returns(CreateValidation());

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-enrollment-id", " ",
            "--expected-enrollment-group-id", "group1");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(validationRequest);
        Assert.Null(validationRequest.EnrollmentId);
        Assert.Equal("group1", validationRequest.EnrollmentGroupId);
    }

    [Fact]
    public async Task ExecuteAsync_PreservesDiagnosisWhenExpectedEnrollmentReadFails()
    {
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(
                CreateDevice(
                    "device1",
                    "failed",
                    errorCode: 401002)));
        Service.ValidateOnboarding(
                Arg.Any<DeviceProvisioningOnboardingValidationRequest>(),
                Arg.Any<CancellationToken>())
            .Returns<OnboardingValidationResult>(_ =>
                throw new InvalidOperationException("Read failed."));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-enrollment-group-id", "group1");

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningDeviceDiagnoseCommandResult);
        Assert.Equal("failed", result.Diagnosis.Diagnosis);
        Assert.Equal(
            "indeterminate",
            result.Diagnosis.ExpectedEnrollmentAssessment?
                .ConfigurationReadiness);
        Assert.Equal("low", result.Diagnosis.EvidenceConfidence);
        Assert.Contains(
            result.Diagnosis.ExecutionLimitations,
            limitation =>
                limitation.Operation == "expectedEnrollment.read");
    }

    [Theory]
    [InlineData("")]
    [InlineData("-device")]
    [InlineData("device!")]
    public async Task ExecuteAsync_RejectsInvalidRegistrationId(
        string registrationId)
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", registrationId);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().GetOnboardingStatus(
            Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RejectsInvalidExpectedHub()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-hub", "https://hub1.azure-devices.net/path");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsBareExpectedHubName()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-hub", "hub1");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().GetOnboardingStatus(
            Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("--expected-journey", "repair")]
    [InlineData("--observed-attempt-count", "0")]
    public async Task ExecuteAsync_RejectsInvalidDiagnosticEvidence(
        string option,
        string value)
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            option, value);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().GetOnboardingStatus(
            Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RejectsMismatchedExpectedIndividualEnrollment()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-enrollment-id", "device2");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsConflictingExpectedEnrollmentTargets()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--expected-enrollment-id", "device1",
            "--expected-enrollment-group-id", "group1");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsReversedObservationWindow()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--first-observed-attempt-utc", "2026-12-08T22:00:00Z",
            "--last-observed-attempt-utc", "2026-12-08T21:00:00Z");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Theory]
    [InlineData("2026-12-08T21:00:00")]
    [InlineData("2026-12-08T21:00:00-05:00")]
    [InlineData("December 8, 2026 21:00 UTC")]
    public async Task ExecuteAsync_RejectsObservationTimestampWithoutExplicitUtc(
        string timestamp)
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--first-observed-attempt-utc", timestamp);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().GetOnboardingStatus(
            Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("2026-12-08T21:00:00Z")]
    [InlineData("2026-12-08T21:00:00.1234567Z")]
    [InlineData("2026-12-08T21:00:00+00:00")]
    public async Task ExecuteAsync_AcceptsExplicitUtcObservationTimestamp(
        string timestamp)
    {
        Service.GetOnboardingStatus(
                Arg.Any<DeviceProvisioningOnboardingStatusRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(CreateStatus(CreateDevice("device1", "missing")));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--first-observed-attempt-utc", timestamp);

        var result = ValidateAndDeserializeResponse(
            response,
            Commands.DeviceProvisioningJsonContext.Default.DeviceProvisioningDeviceDiagnoseCommandResult);
        Assert.Equal(
            TimeSpan.Zero,
            result.Diagnosis.RetryObservations?
                .FirstObservedAttemptUtc?.Offset);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsPrivateKeyInObservedDeviceError()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--observed-device-error",
            "-----BEGIN PRIVATE KEY----- secret -----END PRIVATE KEY-----");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsOversizedObservedDeviceError()
    {
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--service", "dps1",
            "--registration-id", "device1",
            "--observed-device-error", new string('x', 2049));

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    private static OnboardingStatusResult CreateStatus(
        OnboardingDeviceStatusResult device) =>
        new(
            "issuesFound",
            "complete",
            "dps1",
            "Onboarding status: ISSUES FOUND",
            "Active",
            "Succeeded",
            "hub1.azure-devices.net",
            1,
            1,
            0,
            0,
            1,
            0,
            0,
            0,
            0,
            0,
            0,
            1,
            [],
            [],
            [],
            [device]);

    private static OnboardingDeviceStatusResult CreateDevice(
        string registrationId,
        string status,
        int? errorCode = null,
        string errorMessage = "") =>
        new(
            registrationId,
            status,
            string.Empty,
            registrationId,
            string.Empty,
            errorCode,
            errorMessage,
            null,
            null,
            false,
            "Use device diagnosis.");

    private static OnboardingValidationResult CreateValidation() =>
        new(
            "passed",
            "complete",
            "enrollmentGroup",
            "group1",
            "dps1",
            "Readiness: READY",
            "0ne00000000",
            "Active",
            "Succeeded",
            "x509",
            "hashed",
            3,
            0,
            0,
            0,
            0,
            [],
            [],
            null,
            []);
}
