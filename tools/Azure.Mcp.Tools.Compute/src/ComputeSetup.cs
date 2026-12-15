// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Compute.Commands.Disk;
using Azure.Mcp.Tools.Compute.Commands.Vm;
using Azure.Mcp.Tools.Compute.Commands.Vmss;
using Azure.Mcp.Tools.Compute.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Compute;

/// <summary>
/// Setup class for Compute toolset registration.
/// </summary>
public class ComputeSetup : IAreaSetup
{
    public string Name => "compute";

    public string Title => "Manage Azure Compute Resources";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IComputeService, ComputeService>();

        // VM commands
        services.AddSingleton<VmGetCommand>();
        services.AddSingleton<VmCreateCommand>();
        services.AddSingleton<VmUpdateCommand>();
        services.AddSingleton<VmDeleteCommand>();
        services.AddSingleton<VmPowerStateCommand>();

        // VMSS commands
        services.AddSingleton<VmssGetCommand>();
        services.AddSingleton<VmssCreateCommand>();
        services.AddSingleton<VmssUpdateCommand>();
        services.AddSingleton<VmssDeleteCommand>();

        // Disk commands
        services.AddSingleton<DiskCreateCommand>();
        services.AddSingleton<DiskDeleteCommand>();
        services.AddSingleton<DiskGetCommand>();
        services.AddSingleton<DiskUpdateCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var compute = new CommandGroup(Name,
            "Azure Compute: list, get, create, update, and delete virtual machines, VM scale sets, and managed disks; " +
            "change VM power state (start, stop, deallocate, restart). VM and VMSS creation requires --image and defaults " +
            "to Standard_D2s_v5. Deleting resources is destructive; access is limited to resources permitted by Azure RBAC " +
            "for the authenticated user.",
            Title);

        // Create VM subgroup
        var vm = new CommandGroup("vm", "Virtual Machine operations - Commands for managing and monitoring Azure Virtual Machines including lifecycle, status, creation, and size information.");
        compute.AddSubGroup(vm);

        // Register VM commands
        vm.AddCommand<VmGetCommand>(serviceProvider);
        vm.AddCommand<VmCreateCommand>(serviceProvider);
        vm.AddCommand<VmUpdateCommand>(serviceProvider);
        vm.AddCommand<VmDeleteCommand>(serviceProvider);
        vm.AddCommand<VmPowerStateCommand>(serviceProvider);

        // Create VMSS subgroup
        var vmss = new CommandGroup("vmss", "Virtual Machine Scale Set operations - Commands for managing and monitoring Azure Virtual Machine Scale Sets including scale set details, instances, and rolling upgrades.");
        compute.AddSubGroup(vmss);

        // Register VMSS commands
        vmss.AddCommand<VmssGetCommand>(serviceProvider);
        vmss.AddCommand<VmssCreateCommand>(serviceProvider);
        vmss.AddCommand<VmssUpdateCommand>(serviceProvider);
        vmss.AddCommand<VmssDeleteCommand>(serviceProvider);

        // Create Disk subgroup
        var disk = new CommandGroup(
            "disk",
            "Managed Disk operations - Get details about Azure managed disks in your subscription.");
        compute.AddSubGroup(disk);

        // Register Disk commands
        disk.AddCommand<DiskCreateCommand>(serviceProvider);
        disk.AddCommand<DiskDeleteCommand>(serviceProvider);
        disk.AddCommand<DiskGetCommand>(serviceProvider);
        disk.AddCommand<DiskUpdateCommand>(serviceProvider);

        return compute;
    }
}
