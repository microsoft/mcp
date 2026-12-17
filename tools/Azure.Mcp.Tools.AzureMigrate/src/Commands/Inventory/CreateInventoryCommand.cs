// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// Walking-skeleton command that creates a placeholder Azure Catalyst server inventory.
/// It calls no backend; it exists to validate the end-to-end hosting, auth and plugin path.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "create",
    Title = "Create Azure Catalyst Inventory",
    Description = "Creates a new, empty Azure Catalyst server inventory for the signed-in user and returns its identifier. " +
        "Use when the user wants to start a new inventory of their server estate. " +
        "Returns 'inventoryId', 'inventoryName', 'region' and 'status'.",
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class CreateInventoryCommand(ILogger<CreateInventoryCommand> logger)
    : BaseCommand<CreateInventoryOptions, CreateInventoryCommand.CreateInventoryCommandResult>
{
    internal const string CommandId = "5b7e2c1a-9d4f-4e3b-a6c8-1f0d2e3b4a5c";
    internal const string CreatedStatus = "Created";

    /// <inheritdoc/>
    public override Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        CreateInventoryOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = new CreateInventoryCommandResult(
                Guid.NewGuid().ToString(),
                options.InventoryName,
                options.Region,
                CreatedStatus);

            context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.CreateInventoryCommandResult);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating inventory {InventoryName}", options.InventoryName);
            HandleException(context, ex);
        }

        return Task.FromResult(context.Response);
    }

    /// <summary>
    /// Represents the result of the CreateInventoryCommand.
    /// </summary>
    /// <param name="InventoryId">The generated inventory identifier.</param>
    /// <param name="InventoryName">The inventory display name.</param>
    /// <param name="Region">The optional target region.</param>
    /// <param name="Status">The inventory status.</param>
    public sealed record CreateInventoryCommandResult(string InventoryId, string InventoryName, string? Region, string Status);
}
