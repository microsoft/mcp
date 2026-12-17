// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record OnboardingStatusResult(
    string OverallStatus,
    string StatusCompleteness,
    string ServiceName,
    string CustomerSummary,
    string ServiceState,
    string ProvisioningState,
    string? ExpectedHub,
    int RequestedDeviceCount,
    int ObservedDeviceCount,
    int AssignedCount,
    int AssigningCount,
    int FailedCount,
    int DisabledCount,
    int UnassignedCount,
    int MissingCount,
    int UnknownCount,
    int IndeterminateCount,
    int? ExpectedHubMatchCount,
    int? ExpectedHubMismatchCount,
    List<OnboardingHubDistribution> HubDistribution,
    List<OnboardingValidationExecutionLimitation> ExecutionLimitations,
    List<string> Limitations,
    List<OnboardingDeviceStatusResult>? DeviceResults);
