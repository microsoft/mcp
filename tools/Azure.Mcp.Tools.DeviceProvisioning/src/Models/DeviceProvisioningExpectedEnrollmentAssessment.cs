// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record DeviceProvisioningExpectedEnrollmentAssessment(
    string TargetType,
    string TargetId,
    string ConfigurationReadiness,
    string EvidenceCompleteness,
    string AttestationType,
    int BlockerCount,
    int WarningCount,
    int UnverifiedCount,
    bool AuthoritativeMatchEstablished,
    string CustomerSummary,
    List<OnboardingValidationFinding> Findings,
    List<OnboardingValidationExecutionLimitation> ExecutionLimitations,
    List<string> Limitations);
