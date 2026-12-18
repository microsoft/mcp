// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.ServiceFabric.Commands.ManagedCluster;
using Azure.Mcp.Tools.ServiceFabric.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.ServiceFabric;

public class ServiceFabricSetup : IAreaSetup
{
    public string Name => "servicefabric";
    public string Title => "Manage Azure Service Fabric";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IServiceFabricService, ServiceFabricService>();

        services.AddSingleton<ManagedClusterNodeGetCommand>();
        services.AddSingleton<ManagedClusterNodeTypeRestartCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var serviceFabric = new CommandGroup(
            Name,
            "Azure Service Fabric managed clusters: get nodes, including node type, status, IP addresses, and fault/upgrade " +
            "domains; restart selected nodes of a node type.",
            Title);

        var managedCluster = new CommandGroup(
            "managedcluster",
            "Service Fabric managed cluster operations - Commands for managing Service Fabric managed clusters.");
        serviceFabric.AddSubGroup(managedCluster);

        var node = new CommandGroup(
            "node",
            "Node operations - Commands for getting and querying nodes in a Service Fabric managed cluster.");
        managedCluster.AddSubGroup(node);

        node.AddCommand<ManagedClusterNodeGetCommand>(serviceProvider);

        var nodetype = new CommandGroup(
            "nodetype",
            "Node type operations - Commands for managing node types in a Service Fabric managed cluster.");
        managedCluster.AddSubGroup(nodetype);

        nodetype.AddCommand<ManagedClusterNodeTypeRestartCommand>(serviceProvider);

        return serviceFabric;
    }
}
