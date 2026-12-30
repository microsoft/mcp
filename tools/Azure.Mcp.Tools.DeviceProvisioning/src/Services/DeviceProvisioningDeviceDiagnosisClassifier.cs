// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class DeviceProvisioningDeviceDiagnosisClassifier
{
    public static string GetDiagnosis(
        OnboardingDeviceStatusResult device) =>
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

    public static string GetDiagnosticCategory(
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

    public static string GetFindingStatus(
        OnboardingDeviceStatusResult device) =>
        device.Status.ToLowerInvariant() switch
        {
            "assigned" when device.ExpectedHubMatch != false => "passed",
            "failed" or "disabled" => "blocker",
            "indeterminate" or "unknown" => "unverified",
            _ => "warning"
        };

    public static string FormatDiagnosis(string diagnosis) =>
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
}
