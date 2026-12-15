// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static class DeviceProvisioningDeviceJourneyEvaluator
{
    public static string GetEvidenceConfidence(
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
            !IsConsistent(context.ExpectedJourney, status) ||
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

    public static void AddActions(
        List<string> actions,
        string expectedJourney,
        string status)
    {
        switch (expectedJourney)
        {
            case "firstProvisioning":
                actions.Add("Treat this as a first-provisioning journey and validate enrollment and attestation readiness before changing assignment state.");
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

    public static bool IsConsistent(
        string expectedJourney,
        string status) =>
        expectedJourney switch
        {
            "reconnect" => string.Equals(
                status,
                "assigned",
                StringComparison.OrdinalIgnoreCase),
            _ => true
        };
}
