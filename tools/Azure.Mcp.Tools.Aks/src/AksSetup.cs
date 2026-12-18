// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Aks.Commands.Cluster;
using Azure.Mcp.Tools.Aks.Commands.Nodepool;
using Azure.Mcp.Tools.Aks.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Aks;

public class AksSetup : IAreaSetup
{
    public string Name => "aks";
    public string Title => "Manage Azure Kubernetes Service";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IAksService, AksService>();

        services.AddSingleton<ClusterGetCommand>();
        services.AddSingleton<NodepoolGetCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        // Create AKS command group
        var aks = new CommandGroup(Name,
            "Azure Kubernetes Service: query AKS cluster and node pool metadata (resource IDs, network endpoints, identity, " +
            "provisioning state) across subscriptions. Not for kubectl, pod lifecycle, or in-cluster deployments; use " +
            "Kubernetes-native tooling.",
            Title);

        // Create AKS subgroups
        var cluster = new CommandGroup("cluster", "AKS cluster operations - Commands for listing and managing AKS clusters in your Azure subscription.");
        aks.AddSubGroup(cluster);
        var nodepool = new CommandGroup("nodepool", "AKS node pool operations - Commands for listing and managing AKS node pools for an AKS cluster.");
        aks.AddSubGroup(nodepool);

        // Register AKS commands
        cluster.AddCommand<ClusterGetCommand>(serviceProvider);

        nodepool.AddCommand<NodepoolGetCommand>(serviceProvider);

        return aks;
    }
}
