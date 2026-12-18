// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using Fabric.Mcp.Tools.Core.Commands;
using Fabric.Mcp.Tools.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core;

public class FabricCoreSetup : IAreaSetup
{
    public string Name => "core";
    public string Title => "Microsoft Fabric Core";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IFabricItemDefinitionFileService, FabricItemDefinitionFileService>();
        services.AddSingleton<IFabricItemDefinitionInputService, FabricItemDefinitionInputService>();
        services.AddSingleton<IFabricItemDefinitionExportService, FabricItemDefinitionExportService>();
        services.AddHttpClient<IFabricCoreService, FabricCoreService>()
            .ConfigurePrimaryHttpMessageHandler(static (handler, _) =>
            {
                // Retain configured wrappers and proxy settings while disabling transport-level redirects.
                while (handler is DelegatingHandler { InnerHandler: { } innerHandler })
                {
                    handler = innerHandler;
                }

                if (handler is HttpClientHandler httpHandler)
                {
                    httpHandler.AllowAutoRedirect = false;
                }
                else if (handler is SocketsHttpHandler socketsHandler)
                {
                    socketsHandler.AllowAutoRedirect = false;
                }
            });
        services.AddSingleton<CapacityGetCommand>();
        services.AddSingleton<CapacityListCommand>();
        services.AddSingleton<FolderCreateCommand>(CreateFolderCreateCommand);
        services.AddSingleton<FolderDeleteCommand>(CreateFolderDeleteCommand);
        services.AddSingleton<FolderGetCommand>(CreateFolderGetCommand);
        services.AddSingleton<FolderListCommand>(CreateFolderListCommand);
        services.AddSingleton<FolderMoveCommand>(CreateFolderMoveCommand);
        services.AddSingleton<FolderUpdateCommand>(CreateFolderUpdateCommand);
        services.AddSingleton<ItemCreateCommand>(CreateItemCreateCommand);
        services.AddSingleton<ItemDefinitionUpdateCommand>(CreateItemDefinitionUpdateCommand);
        services.AddSingleton<ItemDeleteCommand>(CreateItemDeleteCommand);
        services.AddSingleton<ItemDefinitionGetCommand>(CreateItemDefinitionGetCommand);
        services.AddSingleton<ItemGetCommand>();
        services.AddSingleton<ItemListCommand>();
        services.AddSingleton<ItemMoveCommand>(CreateItemMoveCommand);
        services.AddSingleton<ItemUpdateCommand>();
        services.AddSingleton<OperationStateGetCommand>();
        services.AddSingleton<OperationResultGetCommand>();
        services.AddSingleton<CatalogSearchCommand>();
        services.AddSingleton<WorkspaceAssignToCapacityCommand>();
        services.AddSingleton<WorkspaceCreateCommand>();
        services.AddSingleton<WorkspaceDeleteCommand>();
        services.AddSingleton<WorkspaceGetCommand>();
        services.AddSingleton<WorkspaceListCommand>();
        services.AddSingleton<WorkspaceRoleAssignmentAddCommand>(CreateWorkspaceRoleAssignmentAddCommand);
        services.AddSingleton<WorkspaceRoleAssignmentDeleteCommand>(CreateWorkspaceRoleAssignmentDeleteCommand);
        services.AddSingleton<WorkspaceRoleAssignmentGetCommand>(CreateWorkspaceRoleAssignmentGetCommand);
        services.AddSingleton<WorkspaceRoleAssignmentListCommand>(CreateWorkspaceRoleAssignmentListCommand);
        services.AddSingleton<WorkspaceRoleAssignmentUpdateCommand>(CreateWorkspaceRoleAssignmentUpdateCommand);
        services.AddSingleton<WorkspaceUpdateCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var fabricCore = new CommandGroup(Name,
            "Microsoft Fabric core operations for capacities, workspaces, workspace folders, workspace role assignments, " +
            "items, item definitions, OneLake catalog search, and long-running operations. Covers: get and list capacities " +
            "and submit workspace capacity assignments (without waiting); create (optionally with capacity and domain), " +
            "get, list (optionally filtered by caller role), update, and delete workspaces (deletion removes their items); " +
            "list, get, create, rename, move within a workspace, and delete empty logical folders; get, list, add, update, " +
            "and delete workspace role assignments by explicit IDs without directory lookups; search the OneLake catalog " +
            "for items across workspaces; list, get, create, move, update, and delete items (permanent deletion only by " +
            "explicit opt-in); get item definitions inline or exported to a new local directory, and replace complete " +
            "definitions from inline content or selected local files; track accepted long-running operations and read their " +
            "results.");

        fabricCore.AddCommand<CapacityGetCommand>(serviceProvider);
        fabricCore.AddCommand<CapacityListCommand>(serviceProvider);
        fabricCore.AddCommand<FolderCreateCommand>(serviceProvider);
        fabricCore.AddCommand<FolderDeleteCommand>(serviceProvider);
        fabricCore.AddCommand<FolderGetCommand>(serviceProvider);
        fabricCore.AddCommand<FolderListCommand>(serviceProvider);
        fabricCore.AddCommand<FolderMoveCommand>(serviceProvider);
        fabricCore.AddCommand<FolderUpdateCommand>(serviceProvider);
        fabricCore.AddCommand<ItemCreateCommand>(serviceProvider);
        fabricCore.AddCommand<ItemDefinitionUpdateCommand>(serviceProvider);
        fabricCore.AddCommand<ItemDeleteCommand>(serviceProvider);
        fabricCore.AddCommand<ItemDefinitionGetCommand>(serviceProvider);
        fabricCore.AddCommand<ItemGetCommand>(serviceProvider);
        fabricCore.AddCommand<ItemListCommand>(serviceProvider);
        fabricCore.AddCommand<ItemMoveCommand>(serviceProvider);
        fabricCore.AddCommand<ItemUpdateCommand>(serviceProvider);
        fabricCore.AddCommand<OperationStateGetCommand>(serviceProvider);
        fabricCore.AddCommand<OperationResultGetCommand>(serviceProvider);
        fabricCore.AddCommand<CatalogSearchCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceAssignToCapacityCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceCreateCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceDeleteCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceGetCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceListCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceRoleAssignmentAddCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceRoleAssignmentDeleteCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceRoleAssignmentGetCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceRoleAssignmentListCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceRoleAssignmentUpdateCommand>(serviceProvider);
        fabricCore.AddCommand<WorkspaceUpdateCommand>(serviceProvider);

        return fabricCore;
    }

    private static WorkspaceRoleAssignmentAddCommand CreateWorkspaceRoleAssignmentAddCommand(IServiceProvider serviceProvider)
    {
        var command = new WorkspaceRoleAssignmentAddCommand(
            serviceProvider.GetRequiredService<ILogger<WorkspaceRoleAssignmentAddCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each add-workspace-role-assignment option at most once.");
            }
        });
        return command;
    }

    private static WorkspaceRoleAssignmentDeleteCommand CreateWorkspaceRoleAssignmentDeleteCommand(IServiceProvider serviceProvider)
    {
        var command = new WorkspaceRoleAssignmentDeleteCommand(
            serviceProvider.GetRequiredService<ILogger<WorkspaceRoleAssignmentDeleteCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each delete-workspace-role-assignment option at most once.");
            }
        });
        return command;
    }

    private static WorkspaceRoleAssignmentUpdateCommand CreateWorkspaceRoleAssignmentUpdateCommand(IServiceProvider serviceProvider)
    {
        var command = new WorkspaceRoleAssignmentUpdateCommand(
            serviceProvider.GetRequiredService<ILogger<WorkspaceRoleAssignmentUpdateCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each update-workspace-role-assignment option at most once.");
            }
        });
        return command;
    }

    private static WorkspaceRoleAssignmentGetCommand CreateWorkspaceRoleAssignmentGetCommand(IServiceProvider serviceProvider)
    {
        var command = new WorkspaceRoleAssignmentGetCommand(
            serviceProvider.GetRequiredService<ILogger<WorkspaceRoleAssignmentGetCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each get-workspace-role-assignment option at most once.");
            }
        });
        return command;
    }

    private static WorkspaceRoleAssignmentListCommand CreateWorkspaceRoleAssignmentListCommand(IServiceProvider serviceProvider)
    {
        var command = new WorkspaceRoleAssignmentListCommand(
            serviceProvider.GetRequiredService<ILogger<WorkspaceRoleAssignmentListCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each list-workspace-role-assignments option at most once.");
            }
        });
        return command;
    }

    private static FolderCreateCommand CreateFolderCreateCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderCreateCommand(
            serviceProvider.GetRequiredService<ILogger<FolderCreateCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each create-folder option at most once.");
            }
        });
        return command;
    }

    private static FolderDeleteCommand CreateFolderDeleteCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderDeleteCommand(
            serviceProvider.GetRequiredService<ILogger<FolderDeleteCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each delete-folder option at most once.");
            }
        });
        return command;
    }

    private static FolderGetCommand CreateFolderGetCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderGetCommand(
            serviceProvider.GetRequiredService<ILogger<FolderGetCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each get-folder option at most once.");
            }
        });
        return command;
    }

    private static FolderListCommand CreateFolderListCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderListCommand(
            serviceProvider.GetRequiredService<ILogger<FolderListCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        if (options.SingleOrDefault(static option => option.Name == "--recursive") is not Option<bool?> recursive ||
            recursive.Required || recursive.HasDefaultValue)
        {
            throw new InvalidOperationException("The list-folders command requires optional Boolean --recursive without a default.");
        }
        recursive.Arity = ArgumentArity.ExactlyOne;
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each list-folders option at most once.");
            }
            if (result.GetResult(recursive) is { Implicit: false } value &&
                (value.Tokens.Count != 1 || !bool.TryParse(value.Tokens[0].Value, out _)))
            {
                result.AddError("Specify --recursive with an explicit true or false value.");
            }
        });
        return command;
    }

    private static FolderMoveCommand CreateFolderMoveCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderMoveCommand(
            serviceProvider.GetRequiredService<ILogger<FolderMoveCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each move-folder option at most once.");
            }
        });
        return command;
    }

    private static FolderUpdateCommand CreateFolderUpdateCommand(IServiceProvider serviceProvider)
    {
        var command = new FolderUpdateCommand(
            serviceProvider.GetRequiredService<ILogger<FolderUpdateCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each update-folder option at most once.");
            }
        });
        return command;
    }

    private static ItemMoveCommand CreateItemMoveCommand(IServiceProvider serviceProvider)
    {
        var command = new ItemMoveCommand(
            serviceProvider.GetRequiredService<ILogger<ItemMoveCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each move-item option at most once.");
            }
        });
        return command;
    }

    private static ItemCreateCommand CreateItemCreateCommand(IServiceProvider serviceProvider)
    {
        var definitionInput = serviceProvider.GetRequiredService<IFabricItemDefinitionInputService>();
        var command = new ItemCreateCommand(
            serviceProvider.GetRequiredService<ILogger<ItemCreateCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>(),
            definitionInput);
        var definition = command.GetCommand();
        var inputOptions = definition.Options
            .Where(static option => option.Name is "--definition" or "--definition-directory" or "--definition-files" or "--definition-format" or
                "--folder-id" or "--creation-payload" or "--options" or "--sensitivity-label-settings")
            .ToArray();
        if (!definitionInput.SupportsLocalFiles)
        {
            // Remove options from this command's collection, not the cached OptionBinder
            // options shared by local and HTTP hosts in the same process.
            foreach (var option in inputOptions.Where(static option =>
                option.Name is "--definition-directory" or "--definition-files" or "--definition-format"))
            {
                definition.Options.Remove(option);
            }
        }
        definition.Validators.Add(result =>
        {
            if (inputOptions.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each item-creation input option at most once.");
            }
        });
        return command;
    }

    private static ItemDefinitionGetCommand CreateItemDefinitionGetCommand(IServiceProvider serviceProvider)
    {
        var export = serviceProvider.GetRequiredService<IFabricItemDefinitionExportService>();
        var command = new ItemDefinitionGetCommand(
            serviceProvider.GetRequiredService<ILogger<ItemDefinitionGetCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>(),
            export);
        var definition = command.GetCommand();
        var options = definition.Options.ToArray();
        if (!export.SupportsLocalFiles)
        {
            // Do not change cached OptionBinder options shared by other hosts.
            definition.Options.Remove(options.Single(static option => option.Name == "--output-directory"));
        }
        definition.Validators.Add(result =>
        {
            if (options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each get-item-definition option at most once.");
            }
        });
        return command;
    }

    private static ItemDefinitionUpdateCommand CreateItemDefinitionUpdateCommand(IServiceProvider serviceProvider)
    {
        var definitionInput = serviceProvider.GetRequiredService<IFabricItemDefinitionInputService>();
        var command = new ItemDefinitionUpdateCommand(
            serviceProvider.GetRequiredService<ILogger<ItemDefinitionUpdateCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>(),
            definitionInput);
        var definition = command.GetCommand();
        var inputOptions = definition.Options.ToArray();
        if (!definitionInput.SupportsLocalFiles)
        {
            // Only this command's collection changes; cached binder options remain available to local hosts.
            foreach (var option in inputOptions.Where(static option =>
                option.Name is "--definition-directory" or "--definition-files" or "--definition-format"))
            {
                definition.Options.Remove(option);
            }
        }
        if (definition.Options.SingleOrDefault(static option => option.Name == "--update-metadata") is not Option<bool?> updateMetadata ||
            updateMetadata.Required || updateMetadata.HasDefaultValue)
        {
            throw new InvalidOperationException("The update-item-definition command requires optional Boolean --update-metadata without a default.");
        }
        updateMetadata.Arity = ArgumentArity.ExactlyOne;
        definition.Validators.Add(result =>
        {
            if (inputOptions.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError("Specify each definition-update option at most once.");
            }
            var metadata = result.GetResult(updateMetadata);
            if (metadata is { Implicit: false } &&
                (metadata.Tokens.Count != 1 || !bool.TryParse(metadata.Tokens[0].Value, out _)))
            {
                result.AddError("Specify --update-metadata with an explicit true or false value.");
            }
        });
        return command;
    }

    private static ItemDeleteCommand CreateItemDeleteCommand(IServiceProvider serviceProvider)
    {
        var command = new ItemDeleteCommand(
            serviceProvider.GetRequiredService<ILogger<ItemDeleteCommand>>(),
            serviceProvider.GetRequiredService<IFabricCoreService>());
        var definition = command.GetCommand();
        if (definition.Options.SingleOrDefault(option => option.Name == "--hard-delete") is not Option<bool?> hardDelete ||
            hardDelete.Required || hardDelete.HasDefaultValue)
        {
            throw new InvalidOperationException("The delete-item command requires an optional Boolean --hard-delete option without a default.");
        }

        hardDelete.Arity = ArgumentArity.ExactlyOne;
        // Keep validation on this command, not on the option cached by OptionBinder.
        definition.Validators.Add(result =>
        {
            var option = result.GetResult(hardDelete);
            if (option is null || option.Implicit)
            {
                return;
            }

            if (option.IdentifierTokenCount != 1 || option.Tokens.Count != 1 ||
                !bool.TryParse(option.Tokens[0].Value, out _))
            {
                result.AddError("Specify --hard-delete at most once with an explicit true or false value.");
            }
        });

        return command;
    }
}
