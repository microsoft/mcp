// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.RegularExpressions;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal static partial class DeviceProvisioningDeviceDiagnosisEvidence
{
    private const int MaximumReturnedErrorLength = 2048;
    private const int MaximumCorrelationIdCount = 10;

    public static List<OnboardingValidationExecutionLimitation>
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

    public static DeviceProvisioningDeviceDiagnosisContext SanitizeContext(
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
                    observations.ObservedDeviceError)
            }
        };
    }

    public static string SanitizeEvidence(string value)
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
            match =>
            {
                var matchedValue = match.Groups["value"].Value;
                var redactedValue = matchedValue.Length > 0 &&
                    matchedValue[0] is '"' or '\''
                    ? $"{matchedValue[0]}[REDACTED]{matchedValue[0]}"
                    : "[REDACTED]";
                return $"{match.Groups["prefix"].Value}{redactedValue}";
            });
        return Truncate(sanitized, MaximumReturnedErrorLength);
    }

    public static DeviceProvisioningDeviceDiagnosisEscalationPackage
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

    public static List<string> BuildRemainingUnknowns(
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

    public static List<string> ExtractCorrelationIds(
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

    public static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength
            ? value
            : string.Concat(value.AsSpan(0, maximumLength - 3), "...");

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

    [GeneratedRegex(
        @"(?:tracking|correlation|request)[-_ ]?id['""]?\s*[:=]\s*['""]?(?<id>[A-Za-z0-9][A-Za-z0-9._-]{7,127})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CorrelationIdRegex();

    [GeneratedRegex(
        @"SharedAccessSignature\s+[^\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharedAccessSignatureRegex();

    [GeneratedRegex(
        @"(?<prefix>['""]?(?<name>SharedAccessKey|SharedAccessKeyName|sig|skn)['""]?\s*[:=]\s*)(?<value>""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|[^,;}&\s]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretAssignmentRegex();
}
