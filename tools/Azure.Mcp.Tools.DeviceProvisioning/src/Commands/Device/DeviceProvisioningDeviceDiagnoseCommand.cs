// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.DeviceProvisioning.Models;
using Azure.Mcp.Tools.DeviceProvisioning.Options.Device;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.DeviceProvisioning.Commands.Device;

[CommandMetadata(
    Id = "35c1b88d-7534-4b0f-be13-c752c07cd0d3",
    Name = "diagnose",
    Title = "Diagnose Device Provisioning Registration",
    Description = """
        Diagnose the latest stored Azure Device Provisioning Service registration state for one device.
        Explains assigned, assigning, failed, disabled, unassigned, missing, unknown, and indeterminate states;
        reports status, substatus, error code and message, assigned IoT Hub, optional expected-Hub comparison,
        journey-aware safety guidance, evidence confidence and unknowns, observed correlation identifiers, a
        redacted escalation package, and optional bounded customer retry observations. It can assess an expected
        enrollment or enrollment-group configuration, but does not claim DPS selected it. Use this for one device
        that failed, is stuck, was disabled, is repeatedly retrying, or was assigned to an unexpected Hub. Use
        onboarding status for cohort progress and onboarding validate for detailed pre-provisioning attestation,
        certificate, allocation, and reprovisioning readiness. This read-only command does not retry or register
        the device, modify enrollments, prove IoT Hub identity existence or connectivity, inspect unrestricted
        device logs or internal service telemetry, reconstruct server-observed attempt history, or claim an
        authoritative root cause. Present diagnosis.customerSummary exactly for a current device-diagnosis request.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class DeviceProvisioningDeviceDiagnoseCommand(
    ILogger<DeviceProvisioningDeviceDiagnoseCommand> logger,
    IDeviceProvisioningOnboardingService service,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<DeviceProvisioningDeviceDiagnoseOptions, DeviceProvisioningDeviceDiagnoseCommand.DeviceProvisioningDeviceDiagnoseCommandResult>(subscriptionResolver)
{
    private const int MaximumObservedDeviceErrorLength = 2048;
    private static readonly string[] SupportedJourneys =
        ["firstProvisioning", "reprovisioning", "reconnect", "unknown"];
    // cspell:disable
    private static readonly string[] UtcTimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"
    ];
    // cspell:enable
    private readonly ILogger<DeviceProvisioningDeviceDiagnoseCommand> _logger = logger;
    private readonly IDeviceProvisioningOnboardingService _service = service;

    public override void PostBindOptions(
        DeviceProvisioningDeviceDiagnoseOptions options)
    {
        base.PostBindOptions(options);
        options.ParsedFirstObservedAttemptUtc =
            ParseUtcTimestamp(options.FirstObservedAttemptUtc);
        options.ParsedLastObservedAttemptUtc =
            ParseUtcTimestamp(options.LastObservedAttemptUtc);
    }

    public override void ValidateOptions(
        DeviceProvisioningDeviceDiagnoseOptions options,
        ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        DeviceProvisioningInputValidator.ValidateServiceName(
            options.Service,
            validationResult);
        DeviceProvisioningInputValidator.ValidateRequiredIdentifier(
            "--registration-id",
            options.RegistrationId,
            validationResult);
        DeviceProvisioningInputValidator.ValidateOptionalIdentifier(
            "--expected-enrollment-id",
            options.ExpectedEnrollmentId,
            validationResult);
        DeviceProvisioningInputValidator.ValidateOptionalIdentifier(
            "--expected-enrollment-group-id",
            options.ExpectedEnrollmentGroupId,
            validationResult);

        if (!string.IsNullOrWhiteSpace(options.ExpectedHub) &&
            (options.ExpectedHub.Length > 253 ||
             Uri.CheckHostName(options.ExpectedHub) != UriHostNameType.Dns ||
             !options.ExpectedHub.Contains('.')))
        {
            const string message =
                "--expected-hub must be a full DNS hostname such as '<name>.azure-devices.net', without a scheme, port, path, or line breaks.";
            validationResult.AddError(message, message);
        }

        if (!string.IsNullOrWhiteSpace(options.ExpectedJourney) &&
            !SupportedJourneys.Contains(
                options.ExpectedJourney,
                StringComparer.OrdinalIgnoreCase))
        {
            const string message =
                "--expected-journey must be firstProvisioning, reprovisioning, reconnect, or unknown.";
            validationResult.AddError(message, message);
        }

        var hasExpectedEnrollment =
            !string.IsNullOrWhiteSpace(options.ExpectedEnrollmentId);
        var hasExpectedEnrollmentGroup =
            !string.IsNullOrWhiteSpace(options.ExpectedEnrollmentGroupId);
        if (hasExpectedEnrollment && hasExpectedEnrollmentGroup)
        {
            const string message =
                "Specify at most one of --expected-enrollment-id or --expected-enrollment-group-id.";
            validationResult.AddError(message, message);
        }

        if (hasExpectedEnrollment &&
            !string.Equals(
                options.ExpectedEnrollmentId,
                options.RegistrationId,
                StringComparison.OrdinalIgnoreCase))
        {
            const string message =
                "--expected-enrollment-id must match --registration-id for an individual enrollment.";
            validationResult.AddError(message, message);
        }

        if (options.ObservedAttemptCount is <= 0 or > 1_000_000)
        {
            const string message =
                "--observed-attempt-count must be between 1 and 1000000.";
            validationResult.AddError(message, message);
        }

        ValidateUtcTimestamp(
            "--first-observed-attempt-utc",
            options.FirstObservedAttemptUtc,
            options.ParsedFirstObservedAttemptUtc,
            validationResult);
        ValidateUtcTimestamp(
            "--last-observed-attempt-utc",
            options.LastObservedAttemptUtc,
            options.ParsedLastObservedAttemptUtc,
            validationResult);

        if (options.ParsedFirstObservedAttemptUtc.HasValue &&
            options.ParsedLastObservedAttemptUtc.HasValue &&
            options.ParsedFirstObservedAttemptUtc >
            options.ParsedLastObservedAttemptUtc)
        {
            const string message =
                "--first-observed-attempt-utc must not be later than --last-observed-attempt-utc.";
            validationResult.AddError(message, message);
        }

        if (options.ObservedDeviceError?.Length >
            MaximumObservedDeviceErrorLength)
        {
            var message =
                $"--observed-device-error must not exceed {MaximumObservedDeviceErrorLength} characters.";
            validationResult.AddError(message, message);
        }

        if (!string.IsNullOrWhiteSpace(options.ObservedDeviceError) &&
            PublicIdentityEvidenceValidator.ContainsPrivateKey(
                options.ObservedDeviceError))
        {
            const string message =
                "--observed-device-error must not contain private-key material.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        DeviceProvisioningDeviceDiagnoseOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            var statusTask = _service.GetOnboardingStatus(
                new DeviceProvisioningOnboardingStatusRequest(
                    options.Service,
                    options.ResourceGroup,
                    options.Subscription!,
                    options.Tenant,
                    [options.RegistrationId],
                    options.ExpectedHub),
                cancellationToken);
            var expectedEnrollmentTask = AssessExpectedEnrollment(
                options,
                cancellationToken);
            await Task.WhenAll(statusTask, expectedEnrollmentTask);

            var status = await statusTask;
            var expectedEnrollmentAssessment =
                await expectedEnrollmentTask;
            var retryObservations = CreateRetryObservations(options);
            var diagnosis = DeviceProvisioningDeviceDiagnosisBuilder.Build(
                status,
                options.RegistrationId,
                options.ExpectedHub,
                new DeviceProvisioningDeviceDiagnosisContext(
                    options.ResourceGroup,
                    options.Subscription!,
                    NormalizeJourney(options.ExpectedJourney),
                    retryObservations,
                    expectedEnrollmentAssessment));

            context.Response.Results = ResponseResult.Create(
                new DeviceProvisioningDeviceDiagnoseCommandResult(
                    diagnosis,
                    AreResultsTruncated: false),
                DeviceProvisioningJsonContext.Default.DeviceProvisioningDeviceDiagnoseCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error diagnosing DPS registration state for service '{ServiceName}'.",
                options.Service);
            HandleException(context, ex);
        }

        return context.Response;
    }

    private async Task<DeviceProvisioningExpectedEnrollmentAssessment?>
        AssessExpectedEnrollment(
            DeviceProvisioningDeviceDiagnoseOptions options,
            CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ExpectedEnrollmentId) &&
            string.IsNullOrWhiteSpace(options.ExpectedEnrollmentGroupId))
        {
            return null;
        }

        var expectedEnrollmentId =
            string.IsNullOrWhiteSpace(options.ExpectedEnrollmentId)
                ? null
                : options.ExpectedEnrollmentId;
        var expectedEnrollmentGroupId =
            string.IsNullOrWhiteSpace(options.ExpectedEnrollmentGroupId)
                ? null
                : options.ExpectedEnrollmentGroupId;
        var targetType = expectedEnrollmentId is null
            ? "enrollmentGroup"
            : "individualEnrollment";
        var targetId = expectedEnrollmentId ??
            expectedEnrollmentGroupId!;

        try
        {
            var validation = await _service.ValidateOnboarding(
                new DeviceProvisioningOnboardingValidationRequest(
                    options.Service,
                    options.ResourceGroup,
                    options.Subscription!,
                    options.Tenant,
                    expectedEnrollmentId,
                    expectedEnrollmentGroupId,
                    null,
                    options.ExpectedHub,
                    null,
                    null,
                    false),
                cancellationToken);

            return new DeviceProvisioningExpectedEnrollmentAssessment(
                validation.TargetType,
                validation.TargetId,
                GetConfigurationReadiness(validation),
                validation.ValidationCompleteness,
                validation.AttestationType,
                validation.BlockerCount,
                validation.WarningCount,
                validation.UnverifiedCount,
                AuthoritativeMatchEstablished: false,
                validation.CustomerSummary,
                validation.Findings,
                validation.ExecutionLimitations,
                validation.Limitations
                    .Append(
                        "This assessment validates the expected enrollment configuration but does not prove that DPS selected it for this device.")
                    .Distinct(StringComparer.Ordinal)
                    .ToList());
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Expected enrollment configuration could not be assessed for DPS service '{ServiceName}'.",
                options.Service);
            var limitation = new OnboardingValidationExecutionLimitation(
                "expectedEnrollment.read",
                "readFailed",
                "The expected enrollment configuration could not be assessed.");
            return new DeviceProvisioningExpectedEnrollmentAssessment(
                targetType,
                targetId,
                "indeterminate",
                "partial",
                string.Empty,
                0,
                0,
                1,
                AuthoritativeMatchEstablished: false,
                "Expected enrollment assessment: INDETERMINATE",
                [],
                [limitation],
                [
                    "The expected enrollment configuration could not be read.",
                    "This assessment does not prove which enrollment DPS selected."
                ]);
        }
    }

    private static DeviceProvisioningDeviceRetryObservations?
        CreateRetryObservations(
            DeviceProvisioningDeviceDiagnoseOptions options)
    {
        if (!options.ObservedAttemptCount.HasValue &&
            !options.ParsedFirstObservedAttemptUtc.HasValue &&
            !options.ParsedLastObservedAttemptUtc.HasValue &&
            string.IsNullOrWhiteSpace(options.ObservedDeviceError))
        {
            return null;
        }

        return new DeviceProvisioningDeviceRetryObservations(
            options.ObservedAttemptCount,
            options.ParsedFirstObservedAttemptUtc,
            options.ParsedLastObservedAttemptUtc,
            options.ObservedDeviceError ?? string.Empty);
    }

    private static DateTimeOffset? ParseUtcTimestamp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !DateTimeOffset.TryParseExact(
                value,
                UtcTimestampFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var timestamp) ||
            timestamp.Offset != TimeSpan.Zero)
        {
            return null;
        }

        return timestamp.ToUniversalTime();
    }

    private static void ValidateUtcTimestamp(
        string optionName,
        string? value,
        DateTimeOffset? parsedValue,
        ValidationResult validationResult)
    {
        if (string.IsNullOrWhiteSpace(value) || parsedValue.HasValue)
        {
            return;
        }

        var message =
            $"{optionName} must be an ISO 8601 UTC timestamp with an explicit 'Z' or '+00:00' offset.";
        validationResult.AddError(message, message);
    }

    private static string GetConfigurationReadiness(
        OnboardingValidationResult validation)
    {
        if (string.Equals(
                validation.ValidationResult,
                "indeterminate",
                StringComparison.OrdinalIgnoreCase))
        {
            return "indeterminate";
        }

        if (validation.BlockerCount > 0)
        {
            return "blocked";
        }

        return validation.WarningCount > 0 ||
            validation.UnverifiedCount > 0 ||
            string.Equals(
                validation.ValidationCompleteness,
                "partial",
                StringComparison.OrdinalIgnoreCase)
            ? "readyWithWarnings"
            : "ready";
    }

    private static string NormalizeJourney(string? journey) =>
        SupportedJourneys.FirstOrDefault(value => string.Equals(
            value,
            journey,
            StringComparison.OrdinalIgnoreCase)) ?? "unknown";

    public record DeviceProvisioningDeviceDiagnoseCommandResult(
        DeviceProvisioningDeviceDiagnosisResult Diagnosis,
        bool AreResultsTruncated);
}
