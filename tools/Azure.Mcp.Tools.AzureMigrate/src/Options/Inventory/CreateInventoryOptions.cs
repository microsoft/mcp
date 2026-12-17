// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Inventory;

/// <summary>
/// Options for the inventory create command.
/// </summary>
public sealed class CreateInventoryOptions
{
    /// <summary>
    /// Gets or sets the display name of the inventory.
    /// </summary>
    [Option(Description = "A short display name for the new server inventory, for example 'contoso-datacenter'.")]
    public required string InventoryName { get; set; }

    /// <summary>
    /// Gets or sets the optional Azure region the inventory is intended for.
    /// </summary>
    [Option(Description = "Optional Azure region the inventory targets, for example 'eastus'.")]
    public string? Region { get; set; }
}
