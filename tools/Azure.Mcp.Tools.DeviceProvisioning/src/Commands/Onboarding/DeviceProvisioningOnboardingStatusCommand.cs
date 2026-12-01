// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.DeviceProvisioning.Models;
using Azure.Mcp.Tools.DeviceProvisioning.Options.Onboarding;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.DeviceProvisioning.Commands.Onboarding;

[CommandMetadata(
    Id = "ed27f7cc-9a8e-4d58-a23a-2ab8d4df9f8a",
    Name = "status",
    Title = "Get Device Provisioning Onboarding Status",
    Description = """
        Get a point-in-time provisioning status snapshot for an explicit cohort of one to 10 Azure Device
        Provisioning Service registration IDs. Reads stored DPS registration state and reports assigned,
        assigning, failed, disabled, unassigned, missing, unknown, and indeterminate counts, assigned-IoT-Hub
        distribution, optional expected-Hub comparison, bounded per-device exceptions, and access limitations.
        Use this after devices begin provisioning to verify cohort progress. Use onboarding validate before
        provisioning to assess enrollment, attestation, certificate, allocation, and reprovisioning readiness.
        This read-only command does not register devices, poll until completion, prove IoT Hub identity existence
        or connectivity, identify the matched enrollment, or infer throttling, repeated attempts, or device retry
        behavior. Responses are compact by default: aggregate results and exceptional devices are returned while
        routine assigned-device details are omitted. Set include-device-details only when every device record is
        required. Present status.customerSummary exactly for a current cohort-status request.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class DeviceProvisioningOnboardingStatusCommand(
    ILogger<DeviceProvisioningOnboardingStatusCommand> logger,
    IDeviceProvisioningOnboardingService service,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<DeviceProvisioningOnboardingStatusOptions, DeviceProvisioningOnboardingStatusCommand.DeviceProvisioningOnboardingStatusCommandResult>(subscriptionResolver)
{
    private const int MaximumDeviceCount = 10;
    private readonly ILogger<DeviceProvisioningOnboardingStatusCommand> _logger = logger;
    private readonly IDeviceProvisioningOnboardingService _service = service;

    public override void ValidateOptions(
        DeviceProvisioningOnboardingStatusOptions options,
        ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        if (!IsValidServiceName(options.Service))
        {
            validationResult.Errors.Add(
                "--service must be 3-64 characters long, contain only letters, numbers, or hyphens, and start and end with a letter or number.");
        }

        if (options.RegistrationIds is not { Length: >= 1 })
        {
            validationResult.Errors.Add(
                $"--registration-ids must contain between 1 and {MaximumDeviceCount} registration IDs.");
            return;
        }

        if (options.RegistrationIds.Length > MaximumDeviceCount)
        {
            validationResult.Errors.Add(
                $"Received {options.RegistrationIds.Length} registration IDs; this request supports at most {MaximumDeviceCount}. " +
                "No devices were assessed. Submit the cohort in batches of 10 or fewer.");
            return;
        }

        var registrationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var registrationId in options.RegistrationIds)
        {
            ValidateIdentifier("--registration-ids", registrationId, validationResult);
            if (!string.IsNullOrWhiteSpace(registrationId) &&
                !registrationIds.Add(registrationId))
            {
                validationResult.Errors.Add(
                    $"--registration-ids contains duplicate registration ID '{registrationId}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(options.ExpectedHub) &&
            (options.ExpectedHub.Length > 253 ||
             options.ExpectedHub.IndexOfAny(['/', '\\', '\r', '\n', ':']) >= 0 ||
             Uri.CheckHostName(options.ExpectedHub) != UriHostNameType.Dns))
        {
            validationResult.Errors.Add(
                "--expected-hub must be a valid DNS hostname without a scheme, port, path, or line breaks.");
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        DeviceProvisioningOnboardingStatusOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            var status = await _service.GetOnboardingStatus(
                new DeviceProvisioningOnboardingStatusRequest(
                    options.Service,
                    options.ResourceGroup,
                    options.Subscription!,
                    options.Tenant,
                    [.. options.RegistrationIds],
                    options.ExpectedHub),
                cancellationToken);
            var includeDeviceDetails = options.IncludeDeviceDetails == true;
            var responseStatus = includeDeviceDetails
                ? status
                : CreateCompactStatus(status);

            context.Response.Results = ResponseResult.Create(
                new DeviceProvisioningOnboardingStatusCommandResult(
                    responseStatus,
                    AreResultsTruncated: false,
                    FullDeviceDetailsIncluded: includeDeviceDetails),
                DeviceProvisioningJsonContext.Default.DeviceProvisioningOnboardingStatusCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error reading DPS onboarding status for service '{ServiceName}'.",
                options.Service);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public record DeviceProvisioningOnboardingStatusCommandResult(
        OnboardingStatusResult Status,
        bool AreResultsTruncated,
        bool FullDeviceDetailsIncluded);

    private static OnboardingStatusResult CreateCompactStatus(
        OnboardingStatusResult status)
    {
        if (status.DeviceResults is not { Count: > 0 } deviceResults)
        {
            return status;
        }

        var exceptionalDeviceResults = deviceResults
            .Where(result =>
                !string.Equals(result.Status, "assigned", StringComparison.OrdinalIgnoreCase) ||
                result.ExpectedHubMatch == false ||
                !string.IsNullOrWhiteSpace(result.Limitation))
            .ToList();

        return status with
        {
            DeviceResults = exceptionalDeviceResults.Count == 0
                ? null
                : exceptionalDeviceResults
        };
    }

    private static void ValidateIdentifier(
        string optionName,
        string? value,
        ValidationResult validationResult)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 128 ||
            !char.IsAsciiLetterOrDigit(value[0]) ||
            !char.IsAsciiLetterOrDigit(value[^1]) ||
            value.Any(ch =>
                !char.IsAsciiLetterOrDigit(ch) &&
                ch is not '.' and not '_' and not '-' and not ':'))
        {
            validationResult.Errors.Add(
                $"{optionName} values must be 1-128 characters long, use letters, numbers, '.', '_', '-', or ':', and start and end with a letter or number.");
        }
    }

    private static bool IsValidServiceName(string value)
    {
        if (value.Length is < 3 or > 64 ||
            value[0] == '-' ||
            value[^1] == '-')
        {
            return false;
        }

        return value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-');
    }
}
