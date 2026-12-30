// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Commands;
using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Microsoft.Mcp.Tests.Client;
using Xunit;

namespace Azure.Mcp.Tools.AzureMigrate.Tests.Inventory;

public interface INoInventoryService
{
}

public class CreateInventoryCommandTests : CommandUnitTestsBase<CreateInventoryCommand, INoInventoryService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        var command = Command.GetCommand();
        Assert.Equal("create", command.Name);
        Assert.Contains("inventory", command.Description);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsCreatedInventory()
    {
        var response = await ExecuteCommandAsync("--inventory-name", "contoso-dc", "--region", "eastus");

        var result = ValidateAndDeserializeResponse(response, AzureMigrateJsonContext.Default.CreateInventoryCommandResult);

        Assert.True(Guid.TryParse(result.InventoryId, out _));
        Assert.Equal("contoso-dc", result.InventoryName);
        Assert.Equal("eastus", result.Region);
        Assert.Equal("Created", result.Status);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutRegion_ReturnsNullRegion()
    {
        var response = await ExecuteCommandAsync("--inventory-name", "contoso-dc");

        var result = ValidateAndDeserializeResponse(response, AzureMigrateJsonContext.Default.CreateInventoryCommandResult);

        Assert.Null(result.Region);
    }

    [Fact]
    public async Task ExecuteAsync_MissingInventoryName_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--region", "eastus");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }
}
