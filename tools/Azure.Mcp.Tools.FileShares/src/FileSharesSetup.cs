// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.FileShares.Commands.FileShare;
using Azure.Mcp.Tools.FileShares.Commands.Informational;
using Azure.Mcp.Tools.FileShares.Commands.PrivateEndpointConnection;
using Azure.Mcp.Tools.FileShares.Commands.Snapshot;
using Azure.Mcp.Tools.FileShares.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.FileShares;

public class FileSharesSetup : IAreaSetup
{
    public string Name => "fileshares";

    public string Title => "Azure File Shares";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IFileSharesService, FileSharesService>();

        services.AddSingleton<FileShareGetCommand>();
        services.AddSingleton<FileShareCreateCommand>();
        services.AddSingleton<FileShareUpdateCommand>();
        services.AddSingleton<FileShareDeleteCommand>();
        services.AddSingleton<FileShareCheckNameAvailabilityCommand>();

        services.AddSingleton<SnapshotGetCommand>();
        services.AddSingleton<SnapshotCreateCommand>();
        services.AddSingleton<SnapshotUpdateCommand>();
        services.AddSingleton<SnapshotDeleteCommand>();

        services.AddSingleton<PrivateEndpointConnectionGetCommand>();
        services.AddSingleton<PrivateEndpointConnectionUpdateCommand>();

        services.AddSingleton<FileShareGetLimitsCommand>();
        services.AddSingleton<FileShareGetProvisioningRecommendationCommand>();
        services.AddSingleton<FileShareGetUsageDataCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var fileShares = new CommandGroup(Name,
            "Azure File Shares: create, get, update, and delete file shares and snapshots; check name availability; get " +
            "limits, usage, and provisioning recommendations; manage private endpoint connections.",
            Title);

        var fileShare = new CommandGroup("fileshare", "File share operations - Commands for managing file shares.");
        fileShares.AddSubGroup(fileShare);

        fileShare.AddCommand<FileShareGetCommand>(serviceProvider);
        fileShare.AddCommand<FileShareCreateCommand>(serviceProvider);
        fileShare.AddCommand<FileShareUpdateCommand>(serviceProvider);
        fileShare.AddCommand<FileShareDeleteCommand>(serviceProvider);
        fileShare.AddCommand<FileShareCheckNameAvailabilityCommand>(serviceProvider);

        var snapshot = new CommandGroup("snapshot", "File share snapshot operations - Commands for managing file share snapshots.");
        fileShare.AddSubGroup(snapshot);

        snapshot.AddCommand<SnapshotGetCommand>(serviceProvider);
        snapshot.AddCommand<SnapshotCreateCommand>(serviceProvider);
        snapshot.AddCommand<SnapshotUpdateCommand>(serviceProvider);
        snapshot.AddCommand<SnapshotDeleteCommand>(serviceProvider);

        var privateEndpoint = new CommandGroup("peconnection", "Private endpoint connection operations - Commands for managing private endpoint connections.");
        fileShare.AddSubGroup(privateEndpoint);

        privateEndpoint.AddCommand<PrivateEndpointConnectionGetCommand>(serviceProvider);
        privateEndpoint.AddCommand<PrivateEndpointConnectionUpdateCommand>(serviceProvider);

        // Register informational commands directly under fileshares
        fileShares.AddCommand<FileShareGetLimitsCommand>(serviceProvider);
        fileShares.AddCommand<FileShareGetProvisioningRecommendationCommand>(serviceProvider);
        fileShares.AddCommand<FileShareGetUsageDataCommand>(serviceProvider);

        return fileShares;
    }
}

