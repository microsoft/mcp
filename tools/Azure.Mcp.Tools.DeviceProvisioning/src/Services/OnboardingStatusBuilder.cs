// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class OnboardingStatusBuilder
{
    private const int MaximumSummaryItems = 12;

    public static OnboardingStatusResult Build(
        DeviceProvisioningOnboardingStatusRequest request,
        DeviceProvisioningServiceDescription service,
        List<OnboardingDeviceStatusResult> deviceResults)
    {
        var assignedCount = CountStatus(deviceResults, "assigned");
        var assigningCount = CountStatus(deviceResults, "assigning");
        var failedCount = CountStatus(deviceResults, "failed");
        var disabledCount = CountStatus(deviceResults, "disabled");
        var unassignedCount = CountStatus(deviceResults, "unassigned");
        var missingCount = CountStatus(deviceResults, "missing");
        var unknownCount = CountStatus(deviceResults, "unknown");
        var indeterminateCount = CountStatus(deviceResults, "indeterminate");
        int? expectedHubMatchCount = string.IsNullOrWhiteSpace(request.ExpectedHub)
            ? null
            : deviceResults.Count(result => result.ExpectedHubMatch == true);
        int? expectedHubMismatchCount = string.IsNullOrWhiteSpace(request.ExpectedHub)
            ? null
            : deviceResults.Count(result => result.ExpectedHubMatch == false);
        var hubDistribution = deviceResults
            .Where(result => !string.IsNullOrWhiteSpace(result.AssignedHub))
            .GroupBy(result => result.AssignedHub, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new OnboardingHubDistribution(group.Key, group.Count()))
            .ToList();
        var executionLimitations = deviceResults
            .Where(result => !string.IsNullOrWhiteSpace(result.Limitation))
            .Select(result => new OnboardingValidationExecutionLimitation(
                "registrationState.read",
                result.LimitationReason ?? "readFailed",
                result.Limitation!,
                string.Equals(
                    result.LimitationReason,
                    "authorizationDenied",
                    StringComparison.Ordinal)
                    ? "Microsoft.Devices/provisioningServices/registrationStates/read"
                    : null))
            .Distinct()
            .ToList();
        var overallStatus = indeterminateCount > 0 || unknownCount > 0
            ? "indeterminate"
            : failedCount > 0 ||
              disabledCount > 0 ||
              expectedHubMismatchCount > 0
                ? "issuesFound"
                : assigningCount > 0 ||
                  unassignedCount > 0 ||
                  missingCount > 0
                    ? "inProgress"
                    : "complete";
        var completeness = executionLimitations.Count > 0
            ? "partial"
            : "complete";
        var observedCount = deviceResults.Count -
            missingCount -
            indeterminateCount;
        var limitations = new List<string>
        {
            "Stored DPS registration state does not prove that the assigned IoT Hub identity exists or that the device can connect to it.",
            "Matched enrollment, repeated attempts, throttling, and device retry behavior are not inferred without additional customer-visible evidence."
        };
        var customerSummary = CreateCustomerSummary(
            overallStatus,
            request,
            deviceResults.Count,
            observedCount,
            assignedCount,
            assigningCount,
            failedCount,
            disabledCount,
            unassignedCount,
            missingCount,
            unknownCount,
            indeterminateCount,
            expectedHubMatchCount,
            expectedHubMismatchCount,
            hubDistribution,
            executionLimitations,
            limitations,
            deviceResults);

        return new OnboardingStatusResult(
            overallStatus,
            completeness,
            request.ServiceName,
            customerSummary,
            service.State,
            service.ProvisioningState,
            request.ExpectedHub,
            deviceResults.Count,
            observedCount,
            assignedCount,
            assigningCount,
            failedCount,
            disabledCount,
            unassignedCount,
            missingCount,
            unknownCount,
            indeterminateCount,
            expectedHubMatchCount,
            expectedHubMismatchCount,
            hubDistribution,
            executionLimitations,
            limitations,
            deviceResults);
    }

    public static OnboardingStatusResult CreateUnavailable(
        DeviceProvisioningOnboardingStatusRequest request,
        string overallStatus,
        string completeness,
        string message,
        OnboardingValidationExecutionLimitation? limitation)
    {
        var limitations = limitation is null
            ? new List<OnboardingValidationExecutionLimitation>()
            : [limitation];
        var customerSummary =
            $"Onboarding status: {FormatStatus(overallStatus)}{Environment.NewLine}{Environment.NewLine}" +
            $"Requested devices: {request.RegistrationIds.Count}. {message}";
        var statusLimitations = new List<string>
        {
            "No device status was inferred when the DPS resource or service-plane evidence was unavailable."
        };
        var summary = new StringBuilder(customerSummary);
        AppendGuidance(summary, limitations, statusLimitations, null);

        return new OnboardingStatusResult(
            overallStatus,
            completeness,
            request.ServiceName,
            summary.ToString(),
            string.Empty,
            string.Empty,
            request.ExpectedHub,
            request.RegistrationIds.Count,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            request.RegistrationIds.Count,
            string.IsNullOrWhiteSpace(request.ExpectedHub) ? null : 0,
            string.IsNullOrWhiteSpace(request.ExpectedHub) ? null : 0,
            [],
            limitations,
            statusLimitations,
            null);
    }

    private static string CreateCustomerSummary(
        string overallStatus,
        DeviceProvisioningOnboardingStatusRequest request,
        int requestedCount,
        int observedCount,
        int assignedCount,
        int assigningCount,
        int failedCount,
        int disabledCount,
        int unassignedCount,
        int missingCount,
        int unknownCount,
        int indeterminateCount,
        int? expectedHubMatchCount,
        int? expectedHubMismatchCount,
        List<OnboardingHubDistribution> hubDistribution,
        List<OnboardingValidationExecutionLimitation> executionLimitations,
        List<string> limitations,
        List<OnboardingDeviceStatusResult> deviceResults)
    {
        var summary = new StringBuilder();
        summary.Append("Onboarding status: ")
            .Append(FormatStatus(overallStatus))
            .AppendLine()
            .AppendLine()
            .AppendLine("| Measure | Result |")
            .AppendLine("|---|---:|")
            .Append("| Requested devices | ")
            .Append(requestedCount)
            .AppendLine(" |")
            .Append("| Stored registration states observed | ")
            .Append(observedCount)
            .AppendLine(" |")
            .Append("| Assigned | ")
            .Append(assignedCount)
            .AppendLine(" |")
            .Append("| Assigning | ")
            .Append(assigningCount)
            .AppendLine(" |")
            .Append("| Failed | ")
            .Append(failedCount)
            .AppendLine(" |")
            .Append("| Disabled | ")
            .Append(disabledCount)
            .AppendLine(" |")
            .Append("| Unassigned | ")
            .Append(unassignedCount)
            .AppendLine(" |")
            .Append("| Missing | ")
            .Append(missingCount)
            .AppendLine(" |")
            .Append("| Unknown | ")
            .Append(unknownCount)
            .AppendLine(" |")
            .Append("| Indeterminate | ")
            .Append(indeterminateCount)
            .AppendLine(" |");

        if (!string.IsNullOrWhiteSpace(request.ExpectedHub))
        {
            summary.Append("| Expected Hub `")
                .Append(request.ExpectedHub)
                .Append("` | ")
                .Append(expectedHubMatchCount)
                .Append(" matches, ")
                .Append(expectedHubMismatchCount)
                .AppendLine(" mismatches |");
        }

        if (hubDistribution.Count > 0)
        {
            summary.AppendLine()
                .Append("Assigned-Hub distribution: ")
                .Append(string.Join(
                    ", ",
                    hubDistribution.Select(item =>
                        $"`{item.Hub}` ({item.DeviceCount})")));
        }

        AppendGuidance(
            summary,
            executionLimitations,
            limitations,
            deviceResults);

        return summary.ToString().TrimEnd();
    }

    private static void AppendGuidance(
        StringBuilder summary,
        IReadOnlyCollection<OnboardingValidationExecutionLimitation> executionLimitations,
        IReadOnlyCollection<string> limitations,
        IReadOnlyCollection<OnboardingDeviceStatusResult>? deviceResults)
    {
        var summaryLimitations = limitations
            .Concat(executionLimitations.Select(FormatExecutionLimitation))
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .Take(MaximumSummaryItems)
            .ToList();
        if (summaryLimitations.Count > 0)
        {
            summary.AppendLine()
                .AppendLine()
                .AppendLine("Limitations:");
            foreach (var limitation in summaryLimitations)
            {
                summary.Append("- ").AppendLine(limitation);
            }
        }

        var actions = deviceResults?
            .Where(IsExceptionalDevice)
            .Where(result => !string.IsNullOrWhiteSpace(result.RecommendedAction))
            .GroupBy(
                result => result.RecommendedAction,
                StringComparer.Ordinal)
            .Select(group => (
                Action: group.Key,
                RegistrationIds: group
                    .Select(result => result.RegistrationId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .Take(MaximumSummaryItems)
            .ToList();
        if (actions is not { Count: > 0 })
        {
            return;
        }

        summary.AppendLine()
            .AppendLine("Recommended actions:");
        foreach (var action in actions)
        {
            summary.Append("- ")
                .Append(string.Join(
                    ", ",
                    action.RegistrationIds.Select(id => $"`{id}`")))
                .Append(": ")
                .AppendLine(action.Action);
        }
    }

    private static string FormatExecutionLimitation(
        OnboardingValidationExecutionLimitation limitation) =>
        string.IsNullOrWhiteSpace(limitation.RequiredAction)
            ? limitation.Message
            : $"{limitation.Message} Required action: {limitation.RequiredAction}.";

    private static bool IsExceptionalDevice(
        OnboardingDeviceStatusResult result) =>
        !string.Equals(result.Status, "assigned", StringComparison.OrdinalIgnoreCase) ||
        result.ExpectedHubMatch == false ||
        !string.IsNullOrWhiteSpace(result.Limitation);

    private static int CountStatus(
        IEnumerable<OnboardingDeviceStatusResult> deviceResults,
        string status) =>
        deviceResults.Count(result =>
            string.Equals(result.Status, status, StringComparison.OrdinalIgnoreCase));

    private static string FormatStatus(string status) =>
        status switch
        {
            "complete" => "COMPLETE",
            "inProgress" => "IN PROGRESS",
            "issuesFound" => "ISSUES FOUND",
            _ => "INDETERMINATE"
        };
}
