// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record DeviceProvisioningDeviceDiagnosisResult(
    string Diagnosis,
    string EvidenceCompleteness,
    string ServiceName,
    string RegistrationId,
    string CustomerSummary,
    string ServiceState,
    string ProvisioningState,
    string Status,
    string Substatus,
    string AssignedHub,
    string DeviceId,
    string? ExpectedHub,
    bool? ExpectedHubMatch,
    int? ErrorCode,
    string ErrorMessage,
    DateTimeOffset? CreatedDateTimeUtc,
    DateTimeOffset? LastUpdatedDateTimeUtc,
    string DiagnosticCategory,
    List<DeviceProvisioningDeviceDiagnosisFinding> Findings,
    List<string> RecommendedActions,
    List<OnboardingValidationExecutionLimitation> ExecutionLimitations,
    List<string> Limitations,
    string ExpectedJourney,
    string EvidenceConfidence,
    List<string> RemainingUnknowns,
    List<string> ObservedCorrelationIds,
    DeviceProvisioningDeviceRetryObservations? RetryObservations,
    DeviceProvisioningExpectedEnrollmentAssessment? ExpectedEnrollmentAssessment,
    DeviceProvisioningDeviceDiagnosisEscalationPackage EscalationPackage);
