// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Inventory;

/// <summary>
/// Options for the inventory create command, which always takes a file.
/// </summary>
public sealed class CreateInventoryOptions
{
    /// <summary>
    /// Gets or sets the session to load the new file into. When omitted, a new session is created; if the caller already has an
    /// active one, nothing is started and the user is asked whether to continue with it or start a new one.
    /// </summary>
    [Option(Description = "Optional. ID of the user's existing inventory session to load a new or edited file into (1-20 characters: letters, digits, '-' or '_'). Pass it only after the user chose to continue with that inventory. Omit to create a new inventory; if the user already has one, nothing is started and the result asks you to let them choose.")]
    public string? SessionId { get; set; }

    /// <summary>
    /// Gets or sets optional instructions passed to the skill with the invocation.
    /// </summary>
    [Option(Description = "Optional instructions for the inventory build, for example 'only include production servers'. Omit when the user gave none.")]
    public string? Message { get; set; }
}
