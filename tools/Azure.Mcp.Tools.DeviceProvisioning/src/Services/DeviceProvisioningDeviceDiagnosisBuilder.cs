// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class DeviceProvisioningDeviceDiagnosisBuilder
{
    public static DeviceProvisioningDeviceDiagnosisResult Build(
        OnboardingStatusResult status,
        string registrationId,
        string? expectedHub,
        DeviceProvisioningDeviceDiagnosisContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(status);
        context ??= new(
            string.Empty,
            string.Empty,
            "unknown",
            null,
            null);
        context =
            DeviceProvisioningDeviceDiagnosisEvidence.SanitizeContext(context);
        var observedDeviceError =
            context.RetryObservations?.ObservedDeviceError;
        var observedCorrelationIdsFromCustomerEvidence =
            DeviceProvisioningDeviceDiagnosisEvidence.ExtractCorrelationIds(
                observedDeviceError);
        var executionLimitations =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildExecutionLimitations(
            status,
            context);

        var limitations = status.Limitations
            .Append(
                "This diagnosis uses the latest stored DPS registration state and does not inspect device-side logs, network traces, the assigned IoT Hub identity, or internal service telemetry.")
            .Append(
                "Diagnostic categories are guidance derived from customer-visible state and error codes; they are not an authoritative root-cause determination.")
            .Concat(context.RetryObservations is null
                ? []
                : [
                    "Retry observations are customer-provided evidence and are not server-observed attempt history."
                ])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var device = status.DeviceResults?
            .SingleOrDefault(result => string.Equals(
                result.RegistrationId,
                registrationId,
                StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            if (IsDpsResourceNotFound(status))
            {
                return BuildDpsResourceNotFound(
                    status,
                    registrationId,
                    expectedHub,
                    limitations,
                    context,
                    executionLimitations,
                    observedCorrelationIdsFromCustomerEvidence);
            }

            return BuildUnavailable(
                status,
                registrationId,
                expectedHub,
                limitations,
                context,
                executionLimitations,
                observedCorrelationIdsFromCustomerEvidence);
        }

        device = device with
        {
            ErrorMessage =
                DeviceProvisioningDeviceDiagnosisEvidence.SanitizeEvidence(
                    device.ErrorMessage)
        };
        var observedCorrelationIds =
            DeviceProvisioningDeviceDiagnosisEvidence.ExtractCorrelationIds(
                device.ErrorMessage,
                observedDeviceError);
        var diagnosis =
            DeviceProvisioningDeviceDiagnosisClassifier.GetDiagnosis(device);
        var category =
            DeviceProvisioningDeviceDiagnosisClassifier.GetDiagnosticCategory(
                device);
        var journey =
            DeviceProvisioningDeviceJourneyEvaluator.Assess(
                context.ExpectedJourney,
                device.Status);
        var remainingUnknowns =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildRemainingUnknowns(
                context);
        var evidenceConfidence =
            DeviceProvisioningDeviceJourneyEvaluator.GetEvidenceConfidence(
            status.StatusCompleteness,
            diagnosis,
            device.ExpectedHubMatch,
            context,
            journey);
        var findings = BuildFindings(
            status,
            device,
            expectedHub,
            category,
            context,
            journey);
        var actions = BuildRecommendedActions(
            status,
            device,
            category,
            context,
            journey);
        var facts = new DeviceProvisioningDeviceDiagnosisFacts(
            status,
            device,
            expectedHub,
            diagnosis,
            category,
            context,
            journey,
            evidenceConfidence,
            observedCorrelationIds,
            remainingUnknowns,
            actions,
            executionLimitations,
            limitations);
        var customerSummary =
            DeviceProvisioningDeviceDiagnosisSummaryBuilder.Build(
                facts);
        var escalationPackage =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildEscalationPackage(
            status,
            device,
            registrationId,
            expectedHub,
            context,
            observedCorrelationIds,
            remainingUnknowns);

        return new DeviceProvisioningDeviceDiagnosisResult(
            diagnosis,
            status.StatusCompleteness,
            status.ServiceName,
            registrationId,
            customerSummary,
            status.ServiceState,
            status.ProvisioningState,
            device.Status,
            device.Substatus,
            device.AssignedHub,
            device.DeviceId,
            expectedHub,
            device.ExpectedHubMatch,
            device.ErrorCode,
            device.ErrorMessage,
            device.CreatedDateTimeUtc,
            device.LastUpdatedDateTimeUtc,
            category,
            findings,
            actions,
            executionLimitations,
            limitations,
            context.ExpectedJourney,
            evidenceConfidence,
            remainingUnknowns,
            observedCorrelationIds,
            context.RetryObservations,
            context.ExpectedEnrollmentAssessment,
            escalationPackage);
    }

    private static DeviceProvisioningDeviceDiagnosisResult BuildDpsResourceNotFound(
        OnboardingStatusResult status,
        string registrationId,
        string? expectedHub,
        List<string> limitations,
        DeviceProvisioningDeviceDiagnosisContext context,
        List<OnboardingValidationExecutionLimitation> executionLimitations,
        List<string> observedCorrelationIds)
    {
        var actions = new List<string>
        {
            "Verify that the DPS service name, resource group, subscription, and tenant identify an existing Device Provisioning Service."
        };
        var findings = new List<DeviceProvisioningDeviceDiagnosisFinding>
        {
            new(
                "dps.arm.read",
                "blocker",
                "The selected DPS ARM resource was not found.")
        };
        var summary = new StringBuilder()
            .AppendLine("Device diagnosis: DPS RESOURCE NOT FOUND")
            .Append("Target: ")
            .Append(status.ServiceName)
            .Append(" / ")
            .AppendLine(registrationId)
            .AppendLine("DPS resource: not found")
            .AppendLine("Stored state: not read");
        var remainingUnknowns =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildRemainingUnknowns(
                context);
        DeviceProvisioningDeviceDiagnosisSummaryBuilder
            .AppendSupplementalEvidence(
            summary,
            context,
            observedCorrelationIds,
            remainingUnknowns);
        DeviceProvisioningDeviceDiagnosisSummaryBuilder.AppendGuidance(
            summary,
            actions,
            executionLimitations,
            limitations);
        var escalationPackage =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildEscalationPackage(
            status,
            null,
            registrationId,
            expectedHub,
            context,
            observedCorrelationIds,
            remainingUnknowns);

        return new DeviceProvisioningDeviceDiagnosisResult(
            "dpsResourceNotFound",
            status.StatusCompleteness,
            status.ServiceName,
            registrationId,
            summary.ToString().TrimEnd(),
            status.ServiceState,
            status.ProvisioningState,
            "unknown",
            string.Empty,
            string.Empty,
            string.Empty,
            expectedHub,
            null,
            null,
            string.Empty,
            null,
            null,
            "dpsResourceNotFound",
            findings,
            actions,
            executionLimitations,
            limitations,
            context.ExpectedJourney,
            "high",
            remainingUnknowns,
            observedCorrelationIds,
            context.RetryObservations,
            context.ExpectedEnrollmentAssessment,
            escalationPackage);
    }

    private static DeviceProvisioningDeviceDiagnosisResult BuildUnavailable(
        OnboardingStatusResult status,
        string registrationId,
        string? expectedHub,
        List<string> limitations,
        DeviceProvisioningDeviceDiagnosisContext context,
        List<OnboardingValidationExecutionLimitation> executionLimitations,
        List<string> observedCorrelationIds)
    {
        var actions = executionLimitations
            .Select(limitation => string.IsNullOrWhiteSpace(limitation.RequiredAction)
                ? "Resolve the reported access or authentication limitation and retry the diagnosis."
                : $"Grant the current identity '{limitation.RequiredAction}' and retry the diagnosis.")
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (actions.Count == 0)
        {
            actions.Add("Retry the diagnosis. If the read continues to fail, verify DPS availability, network access, and the selected Azure context.");
        }

        var findings = new List<DeviceProvisioningDeviceDiagnosisFinding>
        {
            new(
                "registrationState.read",
                "unverified",
                "No stored registration-state evidence was available for diagnosis.")
        };
        var summary = new StringBuilder()
            .AppendLine("Device diagnosis: INDETERMINATE")
            .Append("Target: ")
            .Append(status.ServiceName)
            .Append(" / ")
            .AppendLine(registrationId)
            .Append("DPS resource: ")
            .Append(string.IsNullOrWhiteSpace(status.ServiceState)
                ? "unavailable"
                : status.ServiceState)
            .Append(" / ")
            .AppendLine(string.IsNullOrWhiteSpace(status.ProvisioningState)
                ? "unavailable"
                : status.ProvisioningState)
            .AppendLine("Stored state: unavailable");
        var remainingUnknowns =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildRemainingUnknowns(
                context);
        DeviceProvisioningDeviceDiagnosisSummaryBuilder
            .AppendSupplementalEvidence(
            summary,
            context,
            observedCorrelationIds,
            remainingUnknowns);
        DeviceProvisioningDeviceDiagnosisSummaryBuilder.AppendGuidance(
            summary,
            actions,
            executionLimitations,
            limitations);
        var escalationPackage =
            DeviceProvisioningDeviceDiagnosisEvidence.BuildEscalationPackage(
            status,
            null,
            registrationId,
            expectedHub,
            context,
            observedCorrelationIds,
            remainingUnknowns);

        return new DeviceProvisioningDeviceDiagnosisResult(
            "indeterminate",
            status.StatusCompleteness,
            status.ServiceName,
            registrationId,
            summary.ToString().TrimEnd(),
            status.ServiceState,
            status.ProvisioningState,
            "indeterminate",
            string.Empty,
            string.Empty,
            string.Empty,
            expectedHub,
            null,
            null,
            string.Empty,
            null,
            null,
            "evidenceUnavailable",
            findings,
            actions,
            executionLimitations,
            limitations,
            context.ExpectedJourney,
            "low",
            remainingUnknowns,
            observedCorrelationIds,
            context.RetryObservations,
            context.ExpectedEnrollmentAssessment,
            escalationPackage);
    }

    private static bool IsDpsResourceNotFound(
        OnboardingStatusResult status) =>
        status.DeviceResults is null &&
        string.Equals(
            status.OverallStatus,
            "issuesFound",
            StringComparison.Ordinal) &&
        status.ExecutionLimitations.Count == 0;

    private static List<DeviceProvisioningDeviceDiagnosisFinding> BuildFindings(
        OnboardingStatusResult status,
        OnboardingDeviceStatusResult device,
        string? expectedHub,
        string category,
        DeviceProvisioningDeviceDiagnosisContext context,
        DeviceProvisioningDeviceJourneyAssessment journey)
    {
        var findings = new List<DeviceProvisioningDeviceDiagnosisFinding>
        {
            new(
                "registrationState.status",
                DeviceProvisioningDeviceDiagnosisClassifier.GetFindingStatus(
                    device),
                $"The latest stored registration state is '{device.Status}'."),
            new(
                "diagnosis.category",
                string.Equals(device.Status, "assigned", StringComparison.OrdinalIgnoreCase) &&
                device.ExpectedHubMatch != false
                    ? "informational"
                    : "warning",
                $"The customer-visible evidence maps to diagnostic category '{category}'.")
        };

        if (!string.Equals(
                status.ServiceState,
                "Active",
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                status.ProvisioningState,
                "Succeeded",
                StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new(
                "dps.resource.state",
                "warning",
                $"The DPS resource reports state '{status.ServiceState}' and provisioning state '{status.ProvisioningState}'."));
        }

        if (device.ErrorCode.HasValue ||
            !string.IsNullOrWhiteSpace(device.ErrorMessage))
        {
            findings.Add(new(
                "registrationState.error",
                "warning",
                device.ErrorCode.HasValue
                    ? $"DPS stored error code {device.ErrorCode.Value}."
                    : "DPS stored an error message without an error code."));
        }

        if (!string.IsNullOrWhiteSpace(expectedHub))
        {
            findings.Add(new(
                "registrationState.expectedHub",
                device.ExpectedHubMatch == true ? "passed" : "warning",
                device.ExpectedHubMatch == true
                    ? $"The assigned Hub matches the expected Hub '{expectedHub}'."
                    : string.IsNullOrWhiteSpace(device.AssignedHub)
                        ? $"No assigned Hub is available to compare with expected Hub '{expectedHub}'."
                        : $"The assigned Hub '{device.AssignedHub}' does not match expected Hub '{expectedHub}'."));
        }

        if (context.ExpectedEnrollmentAssessment is { } assessment)
        {
            findings.Add(new(
                "expectedEnrollment.configuration",
                assessment.ConfigurationReadiness switch
                {
                    "ready" => "passed",
                    "blocked" => "blocker",
                    "indeterminate" => "unverified",
                    _ => "warning"
                },
                $"The expected {assessment.TargetType} '{assessment.TargetId}' configuration readiness is '{assessment.ConfigurationReadiness}'."));
            findings.Add(new(
                "expectedEnrollment.authoritativeMatch",
                "unverified",
                "The expected enrollment was assessed for configuration compatibility, but DPS selection was not authoritatively established."));
        }

        if (context.RetryObservations is { } observations)
        {
            findings.Add(new(
                "device.retryObservations",
                "informational",
                observations.ObservedAttemptCount.HasValue
                    ? $"The customer reported {observations.ObservedAttemptCount.Value} provisioning attempts."
                    : "The customer supplied retry or device-side observations without an attempt count."));
        }

        if (journey.Consistency !=
            DeviceProvisioningDeviceJourneyConsistency.NotEvaluated)
        {
            findings.Add(new(
                "journey.consistency",
                journey.Consistency switch
                {
                    DeviceProvisioningDeviceJourneyConsistency.Consistent =>
                        "passed",
                    DeviceProvisioningDeviceJourneyConsistency.Unverified =>
                        "unverified",
                    _ => "warning"
                },
                journey.Consistency switch
                {
                    DeviceProvisioningDeviceJourneyConsistency.Consistent =>
                        $"The expected journey '{journey.ExpectedJourney}' is consistent with stored state '{journey.RegistrationStatus}'.",
                    DeviceProvisioningDeviceJourneyConsistency.Unverified =>
                        $"The expected journey '{journey.ExpectedJourney}' could not be verified from stored state '{journey.RegistrationStatus}'.",
                    _ =>
                        $"The expected journey '{journey.ExpectedJourney}' conflicts with stored state '{journey.RegistrationStatus}'."
                }));
        }

        return findings;
    }

    private static List<string> BuildRecommendedActions(
        OnboardingStatusResult status,
        OnboardingDeviceStatusResult device,
        string category,
        DeviceProvisioningDeviceDiagnosisContext context,
        DeviceProvisioningDeviceJourneyAssessment journey)
    {
        var actions = new List<string>();
        switch (category)
        {
            case "assigned":
                actions.Add("No DPS registration-state remediation is indicated.");
                break;
            case "assignmentMismatch":
                actions.Add("Confirm whether the current assignment is expected under the enrollment allocation and reprovisioning policy.");
                actions.Add("Run onboarding validation against the intended enrollment or enrollment group before forcing reprovisioning.");
                break;
            case "noStoredRegistrationState":
                actions.Add("Confirm that the device has attempted provisioning and that the registration ID is correct.");
                actions.Add("Run onboarding validation before the first provisioning attempt to verify enrollment and attestation readiness.");
                break;
            case "provisioningInProgress":
                actions.Add("Allow the current attempt to complete and ensure the device SDK uses exponential backoff.");
                actions.Add("If the state remains assigning, retry diagnosis and inspect device-side provisioning logs.");
                break;
            case "registrationDisabled":
                actions.Add("Review the enrollment and registration status, then enable the intended provisioning path before retrying.");
                break;
            case "assignmentIncomplete":
                actions.Add("Validate linked IoT Hub availability, allocation configuration, and enrollment readiness before retrying.");
                break;
            case "authenticationOrAttestation":
                actions.Add("Run onboarding validation for the intended enrollment and verify the device attestation evidence, registration ID, and enrollment status.");
                break;
            case "missingEnrollmentOrDependency":
                actions.Add("Verify that the intended enrollment exists, is enabled, and matches the device registration ID.");
                actions.Add("Verify that the intended IoT Hub remains linked and enabled for DPS allocation.");
                break;
            case "requestOrConfiguration":
                actions.Add("Review the stored error message and validate the enrollment, attestation, allocation, and reprovisioning configuration.");
                break;
            case "conflictOrPrecondition":
                actions.Add("Allow any active operation to settle, then verify reprovisioning and assignment preconditions before retrying.");
                break;
            case "throttlingOrQuota":
                actions.Add("Retry with exponential backoff and jitter; avoid synchronized fleet retries.");
                actions.Add("Review DPS traffic and applicable quotas if throttling persists.");
                break;
            case "timeout":
            case "downstreamTimeout":
                actions.Add("Retry with exponential backoff and inspect Azure Service Health if timeouts persist.");
                break;
            case "serviceOrDependency":
                actions.Add("Retry with exponential backoff and inspect Azure Service Health for DPS or downstream dependency impact.");
                actions.Add("If the failure persists, retain the registration ID, timestamps, error code, and error message for support.");
                break;
            case "evidenceUnavailable":
                actions.Add("Resolve the registration-state read limitation and retry the diagnosis.");
                break;
            default:
                actions.Add("Use the stored status, substatus, error code, and error message to guide the next investigation.");
                actions.Add("Run onboarding validation to check customer-visible enrollment and allocation prerequisites.");
                break;
        }

        if (!string.Equals(
                status.ServiceState,
                "Active",
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                status.ProvisioningState,
                "Succeeded",
                StringComparison.OrdinalIgnoreCase))
        {
            actions.Add("Resolve the DPS resource state or provisioning-state issue before relying on subsequent device attempts.");
        }

        DeviceProvisioningDeviceJourneyEvaluator.AddActions(
            actions,
            journey);

        if (context.ExpectedEnrollmentAssessment is { } assessment)
        {
            if (string.Equals(
                    assessment.ConfigurationReadiness,
                    "blocked",
                    StringComparison.Ordinal))
            {
                actions.Add("Resolve the blockers reported for the expected enrollment configuration before the next provisioning attempt.");
            }
            else if (string.Equals(
                    assessment.ConfigurationReadiness,
                    "indeterminate",
                    StringComparison.Ordinal))
            {
                actions.Add("Resolve the expected-enrollment read limitation before relying on enrollment compatibility.");
            }

            foreach (var limitation in assessment.ExecutionLimitations)
            {
                if (!string.IsNullOrWhiteSpace(
                        limitation.RequiredAction))
                {
                    actions.Add(
                        $"Grant the current identity '{limitation.RequiredAction}' before retrying the expected-enrollment assessment.");
                }
            }
        }

        if (context.RetryObservations?.ObservedAttemptCount > 1)
        {
            actions.Add("Review the device SDK retry policy and use exponential backoff with jitter; the reported attempt count is customer-observed rather than server-verified.");
        }

        return actions.Distinct(StringComparer.Ordinal).ToList();
    }

}
