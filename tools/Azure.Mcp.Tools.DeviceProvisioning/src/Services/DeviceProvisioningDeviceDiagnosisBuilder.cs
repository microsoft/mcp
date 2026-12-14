// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.RegularExpressions;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static partial class DeviceProvisioningDeviceDiagnosisBuilder
{
    private const int MaximumSummaryErrorLength = 256;
    private const int MaximumReturnedErrorLength = 2048;
    private const int MaximumCorrelationIdCount = 10;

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
        var observedDeviceError =
            context.RetryObservations?.ObservedDeviceError;
        var observedCorrelationIdsFromCustomerEvidence =
            ExtractCorrelationIds(observedDeviceError);
        context = SanitizeContext(context);
        var executionLimitations = BuildExecutionLimitations(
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

        var observedCorrelationIds = ExtractCorrelationIds(
            device.ErrorMessage,
            observedDeviceError);
        device = device with
        {
            ErrorMessage = SanitizeEvidence(
                device.ErrorMessage,
                MaximumReturnedErrorLength)
        };
        var diagnosis = GetDiagnosis(device);
        var category = GetDiagnosticCategory(device);
        var remainingUnknowns = BuildRemainingUnknowns(context);
        var evidenceConfidence = GetEvidenceConfidence(
            status.StatusCompleteness,
            diagnosis,
            device.Status,
            device.ExpectedHubMatch,
            context);
        var findings = BuildFindings(
            status,
            device,
            expectedHub,
            category,
            context);
        var actions = BuildRecommendedActions(
            status,
            device,
            category,
            context);
        var customerSummary = BuildCustomerSummary(
            status.ServiceName,
            status.ServiceState,
            status.ProvisioningState,
            device,
            expectedHub,
            diagnosis,
            category,
            context,
            evidenceConfidence,
            observedCorrelationIds,
            remainingUnknowns,
            actions,
            executionLimitations,
            limitations);
        var escalationPackage = BuildEscalationPackage(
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
        var remainingUnknowns = BuildRemainingUnknowns(context);
        AppendSupplementalEvidence(
            summary,
            context,
            observedCorrelationIds,
            remainingUnknowns);
        AppendGuidance(
            summary,
            actions,
            executionLimitations,
            limitations);
        var escalationPackage = BuildEscalationPackage(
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
        var remainingUnknowns = BuildRemainingUnknowns(context);
        AppendSupplementalEvidence(
            summary,
            context,
            observedCorrelationIds,
            remainingUnknowns);
        AppendGuidance(
            summary,
            actions,
            executionLimitations,
            limitations);
        var escalationPackage = BuildEscalationPackage(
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
        DeviceProvisioningDeviceDiagnosisContext context)
    {
        var findings = new List<DeviceProvisioningDeviceDiagnosisFinding>
        {
            new(
                "registrationState.status",
                GetFindingStatus(device),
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

        if (!string.Equals(
                context.ExpectedJourney,
                "unknown",
                StringComparison.Ordinal))
        {
            var journeyConsistent = IsJourneyConsistent(
                context.ExpectedJourney,
                device.Status);
            findings.Add(new(
                "journey.consistency",
                journeyConsistent ? "passed" : "warning",
                journeyConsistent
                    ? $"The expected journey '{context.ExpectedJourney}' is consistent with stored state '{device.Status}'."
                    : $"The expected journey '{context.ExpectedJourney}' conflicts with stored state '{device.Status}'."));
        }

        return findings;
    }

    private static List<string> BuildRecommendedActions(
        OnboardingStatusResult status,
        OnboardingDeviceStatusResult device,
        string category,
        DeviceProvisioningDeviceDiagnosisContext context)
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

        AddJourneyActions(
            actions,
            context.ExpectedJourney,
            device.Status);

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

    private static string BuildCustomerSummary(
        string serviceName,
        string serviceState,
        string provisioningState,
        OnboardingDeviceStatusResult device,
        string? expectedHub,
        string diagnosis,
        string category,
        DeviceProvisioningDeviceDiagnosisContext context,
        string evidenceConfidence,
        List<string> observedCorrelationIds,
        List<string> remainingUnknowns,
        List<string> actions,
        List<OnboardingValidationExecutionLimitation> executionLimitations,
        List<string> limitations)
    {
        var summary = new StringBuilder()
            .Append("Device diagnosis: ")
            .AppendLine(FormatDiagnosis(diagnosis))
            .Append("Target: ")
            .Append(serviceName)
            .Append(" / ")
            .AppendLine(device.RegistrationId)
            .Append("Expected journey: ")
            .AppendLine(context.ExpectedJourney)
            .Append("Evidence confidence: ")
            .AppendLine(evidenceConfidence)
            .Append("DPS resource: ")
            .Append(serviceState)
            .Append(" / ")
            .AppendLine(provisioningState)
            .Append("Stored state: ")
            .Append(device.Status);
        if (!string.IsNullOrWhiteSpace(device.Substatus))
        {
            summary.Append(" (").Append(device.Substatus).Append(')');
        }

        summary.AppendLine();
        if (!string.IsNullOrWhiteSpace(device.AssignedHub))
        {
            summary.Append("Assigned Hub: `")
                .Append(device.AssignedHub)
                .AppendLine("`");
        }

        if (!string.IsNullOrWhiteSpace(expectedHub))
        {
            summary.Append("Expected Hub: `")
                .Append(expectedHub)
                .Append("` (")
                .Append(device.ExpectedHubMatch == true
                    ? "match"
                    : device.ExpectedHubMatch == false
                        ? "mismatch"
                        : "not comparable")
                .AppendLine(")");
        }

        if (device.ErrorCode.HasValue ||
            !string.IsNullOrWhiteSpace(device.ErrorMessage))
        {
            summary.Append("Stored error: ")
                .Append(device.ErrorCode?.ToString() ?? "no code");
            if (!string.IsNullOrWhiteSpace(device.ErrorMessage))
            {
                summary.Append(" - ")
                    .Append(Truncate(device.ErrorMessage, MaximumSummaryErrorLength));
            }

            summary.AppendLine();
        }

        summary.Append("Likely category: ").AppendLine(category);
        if (context.RetryObservations is { } observations)
        {
            summary.Append("Customer retry observations: ")
                .Append(observations.ObservedAttemptCount?.ToString() ??
                    "count not provided")
                .AppendLine(" attempt(s)");
        }

        if (context.ExpectedEnrollmentAssessment is { } assessment)
        {
            summary.Append("Expected enrollment: ")
                .Append(assessment.TargetType)
                .Append(" `")
                .Append(assessment.TargetId)
                .Append("` (")
                .Append(assessment.ConfigurationReadiness)
                .AppendLine("; selection not proven)");
        }

        if (observedCorrelationIds.Count > 0)
        {
            summary.Append("Observed correlation identifiers: ")
                .AppendLine(string.Join(", ", observedCorrelationIds));
        }

        if (remainingUnknowns.Count > 0)
        {
            summary.AppendLine()
                .AppendLine("Remaining unknowns:");
            foreach (var unknown in remainingUnknowns)
            {
                summary.Append("- ").AppendLine(unknown);
            }
        }

        AppendGuidance(
            summary,
            actions,
            executionLimitations,
            limitations);
        return summary.ToString().TrimEnd();
    }

    private static void AppendSupplementalEvidence(
        StringBuilder summary,
        DeviceProvisioningDeviceDiagnosisContext context,
        IReadOnlyCollection<string> observedCorrelationIds,
        IReadOnlyCollection<string> remainingUnknowns)
    {
        summary.Append("Expected journey: ")
            .AppendLine(context.ExpectedJourney);
        if (context.RetryObservations is { } observations)
        {
            summary.Append("Customer retry observations: ")
                .Append(observations.ObservedAttemptCount?.ToString() ??
                    "count not provided")
                .AppendLine(" attempt(s)");
        }

        if (context.ExpectedEnrollmentAssessment is { } assessment)
        {
            summary.Append("Expected enrollment: ")
                .Append(assessment.TargetType)
                .Append(" `")
                .Append(assessment.TargetId)
                .Append("` (")
                .Append(assessment.ConfigurationReadiness)
                .AppendLine("; selection not proven)");
        }

        if (observedCorrelationIds.Count > 0)
        {
            summary.Append("Observed correlation identifiers: ")
                .AppendLine(string.Join(", ", observedCorrelationIds));
        }

        if (remainingUnknowns.Count > 0)
        {
            summary.AppendLine()
                .AppendLine("Remaining unknowns:");
            foreach (var unknown in remainingUnknowns)
            {
                summary.Append("- ").AppendLine(unknown);
            }
        }
    }

    private static List<OnboardingValidationExecutionLimitation>
        BuildExecutionLimitations(
            OnboardingStatusResult status,
            DeviceProvisioningDeviceDiagnosisContext context) =>
        status.ExecutionLimitations
            .Concat(
                context.ExpectedEnrollmentAssessment?.ExecutionLimitations ??
                [])
            .DistinctBy(limitation => (
                limitation.Operation,
                limitation.Reason,
                limitation.Message,
                limitation.RequiredAction))
            .ToList();

    private static DeviceProvisioningDeviceDiagnosisContext SanitizeContext(
        DeviceProvisioningDeviceDiagnosisContext context)
    {
        if (context.RetryObservations is not { } observations)
        {
            return context;
        }

        return context with
        {
            RetryObservations = observations with
            {
                ObservedDeviceError = SanitizeEvidence(
                    observations.ObservedDeviceError,
                    MaximumReturnedErrorLength)
            }
        };
    }

    private static string SanitizeEvidence(
        string value,
        int maximumLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (PublicIdentityEvidenceValidator.ContainsPrivateKey(value))
        {
            return "[REDACTED: private-key material removed]";
        }

        var sanitized = SharedAccessSignatureRegex().Replace(
            value,
            "SharedAccessSignature [REDACTED]");
        sanitized = SecretAssignmentRegex().Replace(
            sanitized,
            match => $"{match.Groups["name"].Value}=[REDACTED]");
        return Truncate(sanitized, maximumLength);
    }

    private static DeviceProvisioningDeviceDiagnosisEscalationPackage
        BuildEscalationPackage(
            OnboardingStatusResult status,
            OnboardingDeviceStatusResult? device,
            string registrationId,
            string? expectedHub,
            DeviceProvisioningDeviceDiagnosisContext context,
            List<string> observedCorrelationIds,
            List<string> remainingUnknowns) =>
        new(
            status.ServiceName,
            context.ResourceGroup,
            context.Subscription,
            registrationId,
            context.ExpectedJourney,
            status.StatusCompleteness,
            device?.Status ?? "unavailable",
            device?.Substatus ?? string.Empty,
            device?.AssignedHub ?? string.Empty,
            expectedHub,
            device?.ErrorCode,
            device?.ErrorMessage ?? string.Empty,
            device?.CreatedDateTimeUtc,
            device?.LastUpdatedDateTimeUtc,
            observedCorrelationIds,
            remainingUnknowns,
            BuildAdditionalEvidenceToCollect(context));

    private static List<string> BuildAdditionalEvidenceToCollect(
        DeviceProvisioningDeviceDiagnosisContext context)
    {
        var evidence = new List<string>
        {
            "Customer-visible DPS diagnostics for the relevant time window, when configured.",
            "Device SDK logs showing whether the operation was first provisioning, reprovisioning, or reconnect.",
            "IoT Hub identity and connectivity evidence when assignment succeeded but connectivity remains in question."
        };
        if (context.ExpectedEnrollmentAssessment is null)
        {
            evidence.Add("The intended enrollment or enrollment group configuration and public attestation evidence.");
        }

        return evidence;
    }

    private static List<string> BuildRemainingUnknowns(
        DeviceProvisioningDeviceDiagnosisContext context)
    {
        var unknowns = new List<string>
        {
            context.ExpectedEnrollmentAssessment is null
                ? "Which enrollment DPS selected for this device."
                : "Whether DPS selected the assessed expected enrollment for this device.",
            "Historical DPS stage transitions and server-observed attempt count.",
            "Whether the assigned IoT Hub identity exists and the device can connect.",
            "The authoritative internal service or dependency fault boundary."
        };
        if (context.RetryObservations is null)
        {
            unknowns.Add("Device-side retry behavior and SDK observations.");
        }
        else
        {
            unknowns.Add("Whether the customer-reported retry observations match the complete server-observed history.");
        }

        return unknowns;
    }

    private static string GetEvidenceConfidence(
        string evidenceCompleteness,
        string diagnosis,
        string status,
        bool? expectedHubMatch,
        DeviceProvisioningDeviceDiagnosisContext context)
    {
        if (!string.Equals(
                evidenceCompleteness,
                "complete",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                context.ExpectedEnrollmentAssessment?.EvidenceCompleteness,
                "partial",
                StringComparison.OrdinalIgnoreCase) ||
            !IsJourneyConsistent(context.ExpectedJourney, status) ||
            diagnosis is "indeterminate" or "unknown")
        {
            return "low";
        }

        if (string.Equals(
                diagnosis,
                "complete",
                StringComparison.Ordinal) &&
            expectedHubMatch != false)
        {
            return "high";
        }

        return "medium";
    }

    private static void AddJourneyActions(
        List<string> actions,
        string expectedJourney,
        string status)
    {
        switch (expectedJourney)
        {
            case "firstProvisioning":
                if (string.Equals(
                        status,
                        "assigned",
                        StringComparison.OrdinalIgnoreCase))
                {
                    actions.Add("The expected first-provisioning journey conflicts with an assigned stored state; confirm whether the device was previously provisioned before changing DPS state.");
                }
                else
                {
                    actions.Add("Treat this as a first-provisioning journey and validate enrollment and attestation readiness before changing assignment state.");
                }

                break;
            case "reprovisioning":
                actions.Add("Confirm the enrollment reprovisioning policy and intended migration behavior before initiating another provisioning attempt.");
                break;
            case "reconnect":
                if (string.Equals(
                        status,
                        "assigned",
                        StringComparison.OrdinalIgnoreCase))
                {
                    actions.Add("Treat this as an IoT Hub reconnect journey first; inspect IoT Hub connectivity and device SDK reconnect behavior before sending the device back through DPS.");
                    actions.Add("Do not initiate DPS reprovisioning solely because an already assigned device is disconnected.");
                }
                else
                {
                    actions.Add($"The expected reconnect journey conflicts with stored state '{status}', which does not show a current assignment; verify whether this is actually a provisioning or reprovisioning attempt.");
                }

                break;
            default:
                actions.Add("Confirm whether the intended journey is first provisioning, reprovisioning, or IoT Hub reconnect before taking state-changing action.");
                break;
        }
    }

    private static bool IsJourneyConsistent(
        string expectedJourney,
        string status) =>
        expectedJourney switch
        {
            "reconnect" => string.Equals(
                status,
                "assigned",
                StringComparison.OrdinalIgnoreCase),
            "firstProvisioning" => !string.Equals(
                status,
                "assigned",
                StringComparison.OrdinalIgnoreCase),
            _ => true
        };

    private static List<string> ExtractCorrelationIds(
        params string?[] evidence)
    {
        var identifiers = new List<string>();
        foreach (var value in evidence.Where(value =>
                     !string.IsNullOrWhiteSpace(value)))
        {
            foreach (Match match in CorrelationIdRegex().Matches(value!))
            {
                var identifier = match.Groups["id"].Value;
                if (!identifiers.Contains(
                        identifier,
                        StringComparer.OrdinalIgnoreCase))
                {
                    identifiers.Add(identifier);
                }

                if (identifiers.Count == MaximumCorrelationIdCount)
                {
                    return identifiers;
                }
            }
        }

        return identifiers;
    }

    [GeneratedRegex(
        @"(?:tracking|correlation|request)[-_ ]?id['""]?\s*[:=]\s*['""]?(?<id>[A-Za-z0-9][A-Za-z0-9._-]{7,127})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CorrelationIdRegex();

    [GeneratedRegex(
        @"SharedAccessSignature\s+[^\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharedAccessSignatureRegex();

    [GeneratedRegex(
        @"(?<name>SharedAccessKey|SharedAccessKeyName|sig|skn)\s*=\s*[^;&\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretAssignmentRegex();

    private static void AppendGuidance(
        StringBuilder summary,
        IReadOnlyCollection<string> actions,
        IReadOnlyCollection<OnboardingValidationExecutionLimitation> executionLimitations,
        IReadOnlyCollection<string> limitations)
    {
        if (actions.Count > 0)
        {
            summary.AppendLine()
                .AppendLine("Recommended actions:");
            foreach (var action in actions)
            {
                summary.Append("- ").AppendLine(action);
            }
        }

        var summaryLimitations = limitations
            .Concat(executionLimitations.Select(limitation =>
                string.IsNullOrWhiteSpace(limitation.RequiredAction)
                    ? limitation.Message
                    : $"{limitation.Message} Required action: {limitation.RequiredAction}."))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (summaryLimitations.Count == 0)
        {
            return;
        }

        summary.AppendLine()
            .AppendLine("Limitations:");
        foreach (var limitation in summaryLimitations)
        {
            summary.Append("- ").AppendLine(limitation);
        }
    }

    private static string GetDiagnosis(OnboardingDeviceStatusResult device) =>
        device.Status.ToLowerInvariant() switch
        {
            "assigned" when device.ExpectedHubMatch == false => "assignmentMismatch",
            "assigned" => "complete",
            "assigning" => "inProgress",
            "failed" => "failed",
            "disabled" => "disabled",
            "unassigned" => "unassigned",
            "missing" => "noStoredState",
            "indeterminate" => "indeterminate",
            _ => "unknown"
        };

    private static string GetDiagnosticCategory(
        OnboardingDeviceStatusResult device)
    {
        var normalizedStatus = device.Status.ToLowerInvariant();
        if (normalizedStatus == "assigned")
        {
            return device.ExpectedHubMatch == false
                ? "assignmentMismatch"
                : "assigned";
        }

        return normalizedStatus switch
        {
            "assigning" => "provisioningInProgress",
            "disabled" => "registrationDisabled",
            "unassigned" => "assignmentIncomplete",
            "missing" => "noStoredRegistrationState",
            "indeterminate" => "evidenceUnavailable",
            "unknown" => "unrecognizedState",
            "failed" => CategorizeFailure(device.ErrorCode),
            _ => "unrecognizedState"
        };
    }

    private static string CategorizeFailure(int? errorCode)
    {
        if (!errorCode.HasValue)
        {
            return "reportedFailure";
        }

        if (errorCode.Value == 403001)
        {
            return "registrationDisabled";
        }

        if (errorCode.Value is 429000 or 429001)
        {
            return "throttlingOrQuota";
        }

        if (errorCode.Value == 504000)
        {
            return "downstreamTimeout";
        }

        return (errorCode.Value / 1000) switch
        {
            400 => "requestOrConfiguration",
            401 or 403 => "authenticationOrAttestation",
            404 => "missingEnrollmentOrDependency",
            408 => "timeout",
            409 or 412 => "conflictOrPrecondition",
            429 => "throttlingOrQuota",
            >= 500 and <= 599 => "serviceOrDependency",
            _ => "reportedFailure"
        };
    }

    private static string GetFindingStatus(
        OnboardingDeviceStatusResult device) =>
        device.Status.ToLowerInvariant() switch
        {
            "assigned" when device.ExpectedHubMatch != false => "passed",
            "failed" or "disabled" => "blocker",
            "indeterminate" or "unknown" => "unverified",
            _ => "warning"
        };

    private static string FormatDiagnosis(string diagnosis) =>
        diagnosis switch
        {
            "complete" => "COMPLETE",
            "inProgress" => "IN PROGRESS",
            "assignmentMismatch" => "ASSIGNMENT MISMATCH",
            "failed" => "FAILED",
            "disabled" => "DISABLED",
            "unassigned" => "UNASSIGNED",
            "noStoredState" => "NO STORED STATE",
            "unknown" => "UNKNOWN",
            _ => "INDETERMINATE"
        };

    private static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength
            ? value
            : string.Concat(value.AsSpan(0, maximumLength - 3), "...");
}

internal sealed record DeviceProvisioningDeviceDiagnosisContext(
    string ResourceGroup,
    string Subscription,
    string ExpectedJourney,
    DeviceProvisioningDeviceRetryObservations? RetryObservations,
    DeviceProvisioningExpectedEnrollmentAssessment?
        ExpectedEnrollmentAssessment);
