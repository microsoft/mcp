// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class DeviceProvisioningDeviceDiagnosisSummaryBuilder
{
    private const int MaximumSummaryErrorLength = 256;

    public static string Build(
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
            .AppendLine(
                DeviceProvisioningDeviceDiagnosisClassifier.FormatDiagnosis(
                    diagnosis))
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
                    .Append(
                        DeviceProvisioningDeviceDiagnosisEvidence.Truncate(
                            device.ErrorMessage,
                            MaximumSummaryErrorLength));
            }

            summary.AppendLine();
        }

        summary.Append("Likely category: ").AppendLine(category);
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
        return summary.ToString().TrimEnd();
    }

    public static void AppendSupplementalEvidence(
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

    public static void AppendGuidance(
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
}
