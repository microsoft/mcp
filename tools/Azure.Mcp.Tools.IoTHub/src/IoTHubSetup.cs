// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.IoTHub.Commands.Device;
using Azure.Mcp.Tools.IoTHub.Commands.IoTHub;
using Azure.Mcp.Tools.IoTHub.Commands.Query;
using Azure.Mcp.Tools.IoTHub.Commands.Routing;
using Azure.Mcp.Tools.IoTHub.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.IoTHub;

public class IoTHubSetup : IAreaSetup
{
    public string Name => "iothub";

    public string Title => "Manage Azure IoT Hub";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IIoTHubService, IoTHubService>();
        services.AddSingleton<IIoTHubHostnameResolver, IoTHubHostnameResolver>();
        services.AddSingleton<IIoTHubDeviceService, IoTHubDeviceService>();
        services.AddSingleton<IIoTHubRoutingService, IoTHubRoutingService>();

        services.AddSingleton<IoTHubGetCommand>();
        services.AddSingleton<IoTHubDeviceListCommand>();
        services.AddSingleton<IoTHubDeviceShowCommand>();
        services.AddSingleton<IoTHubDeviceStatisticsCommand>();
        services.AddSingleton<IoTHubDeviceTwinGetCommand>();
        services.AddSingleton<IoTHubQueryRunCommand>();
        services.AddSingleton<IoTHubRoutingEndpointHealthCommand>();
        services.AddSingleton<IoTHubRoutingEndpointDiagnosticsCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var iothub = new CommandGroup(Name,
            "Azure IoT Hub: get hubs; list and show devices, device stats, and device twins; run IoT Hub queries; and check " +
            "routing endpoint health and diagnostics.",
            Title);

        var hub = new CommandGroup("hub", "IoT Hub resource operations.");
        iothub.AddSubGroup(hub);
        hub.AddCommand<IoTHubGetCommand>(serviceProvider);

        var device = new CommandGroup("device", "IoT Hub device registry operations.");
        iothub.AddSubGroup(device);
        device.AddCommand<IoTHubDeviceListCommand>(serviceProvider);
        device.AddCommand<IoTHubDeviceShowCommand>(serviceProvider);
        device.AddCommand<IoTHubDeviceStatisticsCommand>(serviceProvider);

        var twin = new CommandGroup("twin", "IoT Hub device twin operations.");
        device.AddSubGroup(twin);
        twin.AddCommand<IoTHubDeviceTwinGetCommand>(serviceProvider);

        var query = new CommandGroup("query", "IoT Hub query operations.");
        iothub.AddSubGroup(query);
        query.AddCommand<IoTHubQueryRunCommand>(serviceProvider);

        var routing = new CommandGroup("routing", "IoT Hub message-routing operations.");
        iothub.AddSubGroup(routing);
        routing.AddCommand<IoTHubRoutingEndpointHealthCommand>(serviceProvider);
        routing.AddCommand<IoTHubRoutingEndpointDiagnosticsCommand>(serviceProvider);

        return iothub;
    }
}
