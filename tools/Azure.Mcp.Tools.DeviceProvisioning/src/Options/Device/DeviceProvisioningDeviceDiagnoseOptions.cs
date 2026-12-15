// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.DeviceProvisioning.Options.Device;

public sealed class DeviceProvisioningDeviceDiagnoseOptions : ISubscriptionOption
{
    [Option(Description = "The name of the Azure Device Provisioning Service instance.")]
    public required string Service { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "The device registration ID whose latest stored DPS registration state should be diagnosed.")]
    public required string RegistrationId { get; set; }

    [Option(Description = "Optional expected IoT Hub hostname to compare with the stored assignment.")]
    public string? ExpectedHub { get; set; }

    [Option(Description = "Optional expected journey: firstProvisioning, reprovisioning, reconnect, or unknown. Used to produce journey-aware safety guidance.")]
    public string? ExpectedJourney { get; set; }

    [Option(Description = "Optional expected individual enrollment ID for configuration compatibility assessment. It must match --registration-id. Specify at most one expected enrollment target.")]
    public string? ExpectedEnrollmentId { get; set; }

    [Option(Description = "Optional expected enrollment group ID for configuration compatibility assessment. Specify at most one expected enrollment target.")]
    public string? ExpectedEnrollmentGroupId { get; set; }

    [Option(Description = "Optional customer-observed provisioning attempt count. This is treated as customer-provided evidence, not a server-observed retry count.")]
    public int? ObservedAttemptCount { get; set; }

    [Option(Description = "Optional ISO 8601 UTC timestamp when the customer first observed the current provisioning attempts. Include an explicit UTC designator, for example '2026-12-08T21:00:00Z'.")]
    public string? FirstObservedAttemptUtc { get; set; }

    [Option(Description = "Optional ISO 8601 UTC timestamp when the customer most recently observed the current provisioning attempts. Include an explicit UTC designator, for example '2026-12-08T21:05:00Z'.")]
    public string? LastObservedAttemptUtc { get; set; }

    internal DateTimeOffset? ParsedFirstObservedAttemptUtc { get; set; }

    internal DateTimeOffset? ParsedLastObservedAttemptUtc { get; set; }

    [Option(Description = "Optional customer-observed device or SDK error, limited to 2048 characters and treated as untrusted evidence.")]
    public string? ObservedDeviceError { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
