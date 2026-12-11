// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Storage.Commands.Account;
using Azure.Mcp.Tools.Storage.Commands.Blob;
using Azure.Mcp.Tools.Storage.Commands.Blob.Container;
using Azure.Mcp.Tools.Storage.Commands.Disk;
using Azure.Mcp.Tools.Storage.Services;
using Azure.Mcp.Tools.Storage.Table.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Storage;

public class StorageSetup : IAreaSetup
{
    public string Name => "storage";

    public string Title => "Manage Azure Storage";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IStorageService, StorageService>();
        services.AddSingleton<IAttachedDiskService, AttachedDiskService>();
        services.AddSingleton<IStorageIntelligenceService, StorageIntelligenceService>();

        services.AddSingleton<AccountCreateCommand>();
        services.AddSingleton<AccountGetCommand>();

        services.AddSingleton<BlobGetCommand>();
        services.AddSingleton<BlobUploadCommand>();

        services.AddSingleton<ContainerCreateCommand>();
        services.AddSingleton<ContainerGetCommand>();

        services.AddSingleton<DiskDiagnoseCommand>();

        services.AddSingleton<TableListCommand>();
        services.AddSingleton<TableEntityQueryCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var storage = new CommandGroup(Name,
            "Storage operations - Commands for creating, listing, getting, and managing Azure Storage accounts, " +
            "blob containers, blobs, and tables. Use this tool to create storage accounts, list and get storage " +
            "account details (SKU, location, HNS, HTTPS-only settings), create and list blob containers, list " +
            "and get blob properties, upload files to blob storage, list tables, query table entities with OData filters and pagination, and diagnose Azure VM or managed " +
            "disk performance through Storage Intelligence. Covers Azure Blob Storage, Azure Table Storage, storage " +
            "account management, and disk throttling diagnostics. Do not use for Azure Cosmos DB containers, " +
            "Azure Container Registry, or Azure Managed Lustre file systems.",
            Title);

        // Create Storage subgroups
        var storageAccount = new CommandGroup("account", "Storage accounts operations - Commands for listing and managing Storage accounts in your Azure subscription.");
        storage.AddSubGroup(storageAccount);

        var blobs = new CommandGroup("blob", "Storage blob operations - Commands for uploading, downloading, and managing blob in your Azure Storage accounts.");
        storage.AddSubGroup(blobs);

        // Create a containers subgroup under blobs
        var blobContainer = new CommandGroup("container", "Storage blob container operations - Commands for managing blob containers in your Azure Storage accounts.");
        blobs.AddSubGroup(blobContainer);

        // Register Storage commands
        storageAccount.AddCommand<AccountCreateCommand>(serviceProvider);
        storageAccount.AddCommand<AccountGetCommand>(serviceProvider);

        blobs.AddCommand<BlobGetCommand>(serviceProvider);
        blobs.AddCommand<BlobUploadCommand>(serviceProvider);

        blobContainer.AddCommand<ContainerCreateCommand>(serviceProvider);
        blobContainer.AddCommand<ContainerGetCommand>(serviceProvider);

        var disks = new CommandGroup("disk", "Disk performance diagnostics powered by the Storage Intelligence service.");
        storage.AddSubGroup(disks);
        disks.AddCommand<DiskDiagnoseCommand>(serviceProvider);

        // Create Table subgroup under storage
        var tables = new CommandGroup("table", "Storage table operations - Commands for managing tables in your Azure Storage accounts.");
        storage.AddSubGroup(tables);

        tables.AddCommand<TableListCommand>(serviceProvider);

        var entities = new CommandGroup("entity", "Read Azure Storage table entities using OData filters, property selection, and pagination.");
        tables.AddSubGroup(entities);
        entities.AddCommand<TableEntityQueryCommand>(serviceProvider);

        return storage;
    }
}
