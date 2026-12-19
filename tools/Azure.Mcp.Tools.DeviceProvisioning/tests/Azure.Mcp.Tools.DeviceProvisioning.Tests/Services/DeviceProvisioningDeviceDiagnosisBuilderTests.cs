// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.DeviceProvisioning.Models;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using Xunit;

namespace Azure.Mcp.Tools.DeviceProvisioning.Tests.Services;

public sealed class DeviceProvisioningDeviceDiagnosisBuilderTests
{
    [Theory]
    [InlineData(400002, "requestOrConfiguration")]
    [InlineData(401002, "authenticationOrAttestation")]
    [InlineData(404000, "missingEnrollmentOrDependency")]
    [InlineData(409000, "conflictOrPrecondition")]
    [InlineData(429001, "throttlingOrQuota")]
    [InlineData(500000, "serviceOrDependency")]
    [InlineData(504000, "downstreamTimeout")]
    public void Build_CategorizesFailedRegistration(
        int errorCode,
        string expectedCategory)
    {
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(
                status: "failed",
                errorCode: errorCode,
                errorMessage: "Provisioning failed.")),
            "device1",
            null);

        Assert.Equal("failed", result.Diagnosis);
        Assert.Equal(expectedCategory, result.DiagnosticCategory);
        Assert.NotEmpty(result.RecommendedActions);
        Assert.Contains(
            errorCode.ToString(),
            result.CustomerSummary,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ReportsExpectedHubMismatch()
    {
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(
                status: "assigned",
                assignedHub: "hub2.azure-devices.net",
                expectedHubMatch: false)),
            "device1",
            "hub1.azure-devices.net");

        Assert.Equal("assignmentMismatch", result.Diagnosis);
        Assert.Equal("assignmentMismatch", result.DiagnosticCategory);
        Assert.Contains(result.Findings, finding =>
            finding.CheckId == "registrationState.expectedHub" &&
            finding.Status == "warning");
    }

    [Fact]
    public void Build_ReportsMissingStateWithoutClaimingFailure()
    {
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: "missing")),
            "device1",
            null);

        Assert.Equal("noStoredState", result.Diagnosis);
        Assert.Equal(
            "noStoredRegistrationState",
            result.DiagnosticCategory);
        Assert.DoesNotContain(
            result.Findings,
            finding => finding.Status == "blocker");
    }

    [Fact]
    public void Build_PreservesUnavailableEvidenceAndRequiredPermission()
    {
        var limitation = new OnboardingValidationExecutionLimitation(
            "registrationState.read",
            "authorizationDenied",
            "The stored registration state could not be read.",
            "Microsoft.Devices/provisioningServices/registrationStates/read");
        var status = CreateStatus(device: null) with
        {
            OverallStatus = "indeterminate",
            StatusCompleteness = "partial",
            ExecutionLimitations = [limitation]
        };

        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            status,
            "device1",
            null);

        Assert.Equal("indeterminate", result.Diagnosis);
        Assert.Equal("partial", result.EvidenceCompleteness);
        Assert.Contains(
            "Microsoft.Devices/provisioningServices/registrationStates/read",
            result.CustomerSummary,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ReportsMissingDpsResourceWithoutRetryAdvice()
    {
        var status = CreateStatus(device: null) with
        {
            OverallStatus = "issuesFound",
            StatusCompleteness = "complete",
            ServiceState = string.Empty,
            ProvisioningState = string.Empty
        };

        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            status,
            "device1",
            null);

        Assert.Equal("dpsResourceNotFound", result.Diagnosis);
        Assert.Equal("complete", result.EvidenceCompleteness);
        Assert.Equal("dpsResourceNotFound", result.DiagnosticCategory);
        Assert.DoesNotContain(
            result.RecommendedActions,
            action => action.Contains("retry", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_ReportsAssignedDeviceAndAbnormalDpsResourceState()
    {
        var status = CreateStatus(CreateDevice(
            status: "assigned",
            assignedHub: "hub1.azure-devices.net",
            expectedHubMatch: true)) with
        {
            ServiceState = "Suspended",
            ProvisioningState = "Failed"
        };

        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            status,
            "device1",
            "hub1.azure-devices.net");

        Assert.Equal("complete", result.Diagnosis);
        Assert.Contains(
            result.Findings,
            finding => finding.CheckId == "registrationState.expectedHub" &&
                finding.Status == "passed");
        Assert.Contains(
            result.Findings,
            finding => finding.CheckId == "dps.resource.state" &&
                finding.Status == "warning");
        Assert.Contains(
            result.RecommendedActions,
            action => action.Contains(
                "DPS resource state",
                StringComparison.Ordinal));
    }

    [Fact]
    public void Build_LabelsUnknownStateConsistently()
    {
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: "futureState")),
            "device1",
            null);

        Assert.Equal("unknown", result.Diagnosis);
        Assert.Contains(
            "Device diagnosis: UNKNOWN",
            result.CustomerSummary,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Build_UsesJourneyAwareSafetyGuidance()
    {
        var context = new DeviceProvisioningDeviceDiagnosisContext(
            "rg1",
            "sub123",
            "reconnect",
            null,
            null);
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: "assigned")),
            "device1",
            null,
            context);

        Assert.Equal("reconnect", result.ExpectedJourney);
        Assert.Equal("high", result.EvidenceConfidence);
        Assert.Contains(
            result.RecommendedActions,
            action => action.Contains(
                "Do not initiate DPS reprovisioning",
                StringComparison.Ordinal));
        Assert.Equal("rg1", result.EscalationPackage.ResourceGroup);
        Assert.NotEmpty(result.RemainingUnknowns);
    }

    [Fact]
    public void Build_TreatsSuccessfulFirstAssignmentAsJourneyConsistent()
    {
        var context = new DeviceProvisioningDeviceDiagnosisContext(
            "rg1",
            "sub123",
            "firstProvisioning",
            null,
            null);
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: "assigned")),
            "device1",
            null,
            context);

        Assert.Equal("high", result.EvidenceConfidence);
        Assert.DoesNotContain(
            result.Findings,
            finding => finding.CheckId == "journey.consistency" &&
                finding.Status == "warning");
        Assert.DoesNotContain(
            result.RecommendedActions,
            action => action.Contains(
                "conflict",
                StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("indeterminate")]
    [InlineData("unknown")]
    public void Build_TreatsUnavailableReconnectStateAsUnverified(
        string status)
    {
        var context = new DeviceProvisioningDeviceDiagnosisContext(
            "rg1",
            "sub123",
            "reconnect",
            null,
            null);
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: status)),
            "device1",
            null,
            context);

        Assert.Equal("low", result.EvidenceConfidence);
        Assert.Contains(
            result.Findings,
            finding => finding.CheckId == "journey.consistency" &&
                finding.Status == "unverified");
        Assert.DoesNotContain(
            result.Findings,
            finding => finding.CheckId == "journey.consistency" &&
                finding.Message.Contains(
                    "conflicts",
                    StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            result.RecommendedActions,
            action => action.Contains(
                "could not be verified",
                StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            result.RecommendedActions,
            action => action.Contains(
                "actually a provisioning or reprovisioning attempt",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_ExtractsObservedCorrelationIdentifiers()
    {
        var context = new DeviceProvisioningDeviceDiagnosisContext(
            "rg1",
            "sub123",
            "firstProvisioning",
            new DeviceProvisioningDeviceRetryObservations(
                3,
                DateTimeOffset.Parse("2026-12-08T21:00:00Z"),
                DateTimeOffset.Parse("2026-12-08T21:05:00Z"),
                """
                {"requestId":"req-12345678","SharedAccessKey":"requestId=credential-12345678"}
                """),
            null);
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(
                status: "failed",
                errorCode: 504000,
                errorMessage:
                """
                {"trackingId":"abc12345-G2","correlationId":"corr-12345678","sig":"correlationId=credential-87654321"}
                """)),
            "device1",
            null,
            context);

        Assert.Equal(
            ["abc12345-G2", "corr-12345678", "req-12345678"],
            result.ObservedCorrelationIds);
        Assert.DoesNotContain(
            "credential-12345678",
            result.ObservedCorrelationIds);
        Assert.DoesNotContain(
            "credential-87654321",
            result.ObservedCorrelationIds);
        Assert.Contains(
            result.Findings,
            finding => finding.CheckId == "device.retryObservations");
        Assert.Contains(
            result.Limitations,
            limitation => limitation.Contains(
                "customer-provided evidence",
                StringComparison.Ordinal));
        Assert.DoesNotContain(
            "secret",
            result.RetryObservations?.ObservedDeviceError,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "credential-12345678",
            result.RetryObservations?.ObservedDeviceError,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "secret",
            result.ErrorMessage,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "credential-87654321",
            result.ErrorMessage,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "secret",
            result.EscalationPackage.ErrorMessage,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_DoesNotClaimExpectedEnrollmentSelection()
    {
        var assessment = new DeviceProvisioningExpectedEnrollmentAssessment(
            "enrollmentGroup",
            "group1",
            "blocked",
            "complete",
            "x509",
            1,
            0,
            0,
            AuthoritativeMatchEstablished: false,
            "Readiness: BLOCKED",
            [],
            [
                new OnboardingValidationExecutionLimitation(
                    "enrollmentGroup.read",
                    "authorizationDenied",
                    "The expected enrollment group could not be read.",
                    "Microsoft.Devices/provisioningServices/enrollmentGroups/read")
            ],
            [
                "This assessment does not establish which enrollment DPS selected."
            ]);
        var context = new DeviceProvisioningDeviceDiagnosisContext(
            "rg1",
            "sub123",
            "firstProvisioning",
            null,
            assessment);
        var result = DeviceProvisioningDeviceDiagnosisBuilder.Build(
            CreateStatus(CreateDevice(status: "failed")),
            "device1",
            null,
            context);

        Assert.False(
            result.ExpectedEnrollmentAssessment?
                .AuthoritativeMatchEstablished);
        Assert.Contains(
            result.Findings,
            finding =>
                finding.CheckId == "expectedEnrollment.authoritativeMatch" &&
                finding.Status == "unverified");
        Assert.Contains(
            result.RecommendedActions,
            action => action.Contains(
                "expected enrollment configuration",
                StringComparison.Ordinal));
        Assert.Contains(
            result.RecommendedActions,
            action => action.Contains(
                "Microsoft.Devices/provisioningServices/enrollmentGroups/read",
                StringComparison.Ordinal));
        Assert.Contains(
            result.ExecutionLimitations,
            limitation => limitation.Operation == "enrollmentGroup.read");
    }

    private static OnboardingStatusResult CreateStatus(
        OnboardingDeviceStatusResult? device) =>
        new(
            "complete",
            "complete",
            "dps1",
            "Onboarding status: COMPLETE",
            "Active",
            "Succeeded",
            null,
            1,
            device is null ? 0 : 1,
            device?.Status == "assigned" ? 1 : 0,
            device?.Status == "assigning" ? 1 : 0,
            device?.Status == "failed" ? 1 : 0,
            device?.Status == "disabled" ? 1 : 0,
            device?.Status == "unassigned" ? 1 : 0,
            device?.Status == "missing" ? 1 : 0,
            device?.Status == "unknown" ? 1 : 0,
            device?.Status == "indeterminate" ? 1 : 0,
            null,
            null,
            [],
            [],
            [],
            device is null ? null : [device]);

    private static OnboardingDeviceStatusResult CreateDevice(
        string status,
        int? errorCode = null,
        string errorMessage = "",
        string assignedHub = "",
        bool? expectedHubMatch = null) =>
        new(
            "device1",
            status,
            assignedHub,
            "device1",
            string.Empty,
            errorCode,
            errorMessage,
            null,
            null,
            expectedHubMatch,
            "Use device diagnosis.");
}
