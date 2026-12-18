// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal sealed record DeviceProvisioningDeviceDiagnosisFacts(
    OnboardingStatusResult Status,
    OnboardingDeviceStatusResult Device,
    string? ExpectedHub,
    string Diagnosis,
    string DiagnosticCategory,
    DeviceProvisioningDeviceDiagnosisContext Context,
    DeviceProvisioningDeviceJourneyAssessment Journey,
    string EvidenceConfidence,
    List<string> ObservedCorrelationIds,
    List<string> RemainingUnknowns,
    List<string> RecommendedActions,
    List<OnboardingValidationExecutionLimitation> ExecutionLimitations,
    List<string> Limitations);
