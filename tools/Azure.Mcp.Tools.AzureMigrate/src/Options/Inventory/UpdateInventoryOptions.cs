// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Inventory;

/// <summary>
/// Options for the inventory update command, which changes an existing inventory from text alone.
/// </summary>
public sealed class UpdateInventoryOptions
{
    /// <summary>
    /// Gets or sets the inventory session to update.
    /// </summary>
    [Option(Description = "Required. ID of the inventory session to update, as returned by an earlier inventory result (1-20 characters: letters, digits, '-' or '_').")]
    public string? SessionId { get; set; }

    /// <summary>
    /// Gets or sets the change or question, in the user's words.
    /// </summary>
    [Option(Description = "Required. The user's change or question as written, for example 'set server web-01's OS to Windows Server 2025', 'memory is in GB' or 'which servers have no storage capacity?'.")]
    public string? Message { get; set; }
}
