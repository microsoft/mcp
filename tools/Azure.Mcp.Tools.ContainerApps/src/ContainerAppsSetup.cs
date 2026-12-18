// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.ContainerApps.Commands.ContainerApp;
using Azure.Mcp.Tools.ContainerApps.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.ContainerApps;

public class ContainerAppsSetup : IAreaSetup
{
    public string Name => "containerapps";

    public string Title => "Azure Container Apps Management";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IContainerAppsService, ContainerAppsService>();

        services.AddSingleton<ContainerAppListCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var containerapps = new CommandGroup(Name,
            "Azure Container Apps: list container apps in a subscription or resource group (read-only).",
            Title);

        containerapps.AddCommand<ContainerAppListCommand>(serviceProvider);

        return containerapps;
    }
}
