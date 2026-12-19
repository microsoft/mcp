// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.DeviceProvisioning.Commands.Device;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Onboarding;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Service;
using Azure.Mcp.Tools.DeviceProvisioning.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.DeviceProvisioning;

public class DeviceProvisioningSetup : IAreaSetup
{
    public string Name => "deviceprovisioning";

    public string Title => "Manage Azure Device Provisioning Service";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddSingleton<IDeviceProvisioningService, DeviceProvisioningService>();
        services.AddSingleton<IDeviceProvisioningOnboardingService, DeviceProvisioningOnboardingService>();
        services.AddSingleton<DeviceProvisioningDeviceDiagnoseCommand>();
        services.AddSingleton<DeviceProvisioningServiceGetCommand>();
        services.AddSingleton<DeviceProvisioningOnboardingStatusCommand>();
        services.AddSingleton<DeviceProvisioningOnboardingValidateCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var deviceProvisioning = new CommandGroup(
            Name,
            "Azure Device Provisioning Service operations.",
            Title);

        var service = new CommandGroup(
            "service",
            "Azure Device Provisioning Service resource operations.");
        deviceProvisioning.AddSubGroup(service);
        service.AddCommand<DeviceProvisioningServiceGetCommand>(serviceProvider);

        var device = new CommandGroup(
            "device",
            "Diagnose Azure Device Provisioning Service device registration state.");
        deviceProvisioning.AddSubGroup(device);
        device.AddCommand<DeviceProvisioningDeviceDiagnoseCommand>(serviceProvider);

        var onboarding = new CommandGroup(
            "onboarding",
            "Validate onboarding configuration and verify provisioning status.");
        deviceProvisioning.AddSubGroup(onboarding);
        onboarding.AddCommand<DeviceProvisioningOnboardingStatusCommand>(serviceProvider);
        onboarding.AddCommand<DeviceProvisioningOnboardingValidateCommand>(serviceProvider);

        return deviceProvisioning;
    }
}
