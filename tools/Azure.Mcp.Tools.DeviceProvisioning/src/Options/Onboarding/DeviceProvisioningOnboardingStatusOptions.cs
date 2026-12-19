// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.DeviceProvisioning.Options.Onboarding;

public sealed class DeviceProvisioningOnboardingStatusOptions : ISubscriptionOption
{
    [Option(Description = "The name of the Azure Device Provisioning Service instance.")]
    public required string Service { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "One to 10 DPS registration IDs whose current stored provisioning status should be read.")]
    public required string[] RegistrationIds { get; set; }

    [Option(Description = "Optional expected IoT Hub hostname to compare with each stored DPS assignment.")]
    public string? ExpectedHub { get; set; }

    [Option(Description = "Whether to include all per-device status records. Defaults to false; aggregate results and exceptional devices are still returned.")]
    public bool? IncludeDeviceDetails { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
