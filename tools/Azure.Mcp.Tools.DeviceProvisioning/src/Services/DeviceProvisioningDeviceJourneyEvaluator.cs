// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class DeviceProvisioningDeviceJourneyEvaluator
{
    public static string GetEvidenceConfidence(
        string evidenceCompleteness,
        string diagnosis,
        bool? expectedHubMatch,
        DeviceProvisioningDeviceDiagnosisContext context,
        DeviceProvisioningDeviceJourneyAssessment journey)
    {
        if (!string.Equals(
                evidenceCompleteness,
                "complete",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                context.ExpectedEnrollmentAssessment?.EvidenceCompleteness,
                "partial",
                StringComparison.OrdinalIgnoreCase) ||
            journey.Consistency is
                DeviceProvisioningDeviceJourneyConsistency.Conflict or
                DeviceProvisioningDeviceJourneyConsistency.Unverified ||
            diagnosis is "indeterminate" or "unknown")
        {
            return "low";
        }

        if (string.Equals(
                diagnosis,
                "complete",
                StringComparison.OrdinalIgnoreCase) &&
            expectedHubMatch != false)
        {
            return "high";
        }

        return "medium";
    }

    public static void AddActions(
        List<string> actions,
        DeviceProvisioningDeviceJourneyAssessment journey)
    {
        switch (journey.ExpectedJourney)
        {
            case "firstProvisioning":
                actions.Add("Treat this as a first-provisioning journey and validate enrollment and attestation readiness before changing assignment state.");
                break;
            case "reprovisioning":
                actions.Add("Confirm the enrollment reprovisioning policy and intended migration behavior before initiating another provisioning attempt.");
                break;
            case "reconnect":
                if (journey.Consistency ==
                    DeviceProvisioningDeviceJourneyConsistency.Consistent)
                {
                    actions.Add("Treat this as an IoT Hub reconnect journey first; inspect IoT Hub connectivity and device SDK reconnect behavior before sending the device back through DPS.");
                    actions.Add("Do not initiate DPS reprovisioning solely because an already assigned device is disconnected.");
                }
                else if (journey.Consistency ==
                    DeviceProvisioningDeviceJourneyConsistency.Unverified)
                {
                    actions.Add("The expected reconnect journey could not be verified from the available stored state; resolve the evidence limitation before deciding whether provisioning or reprovisioning is needed.");
                }
                else
                {
                    actions.Add($"The expected reconnect journey conflicts with stored state '{journey.RegistrationStatus}', which does not show a current assignment; verify whether this is actually a provisioning or reprovisioning attempt.");
                }

                break;
            default:
                actions.Add("Confirm whether the intended journey is first provisioning, reprovisioning, or IoT Hub reconnect before taking state-changing action.");
                break;
        }
    }

    public static DeviceProvisioningDeviceJourneyAssessment Assess(
        string expectedJourney,
        string status)
    {
        var consistency = expectedJourney switch
        {
            "unknown" =>
                DeviceProvisioningDeviceJourneyConsistency.NotEvaluated,
            "reconnect" when string.Equals(
                status,
                "assigned",
                StringComparison.OrdinalIgnoreCase) =>
                DeviceProvisioningDeviceJourneyConsistency.Consistent,
            "reconnect" when IsUnverifiedStatus(status) =>
                DeviceProvisioningDeviceJourneyConsistency.Unverified,
            "reconnect" =>
                DeviceProvisioningDeviceJourneyConsistency.Conflict,
            _ => DeviceProvisioningDeviceJourneyConsistency.Consistent
        };

        return new(expectedJourney, status, consistency);
    }

    private static bool IsUnverifiedStatus(string status) =>
        string.IsNullOrWhiteSpace(status) ||
        string.Equals(
            status,
            "indeterminate",
            StringComparison.OrdinalIgnoreCase) ||
        string.Equals(
            status,
            "unknown",
            StringComparison.OrdinalIgnoreCase);
}
