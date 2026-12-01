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
    /// Gets or sets the session to load the new file into. When omitted, a new session is created, or the caller's active one is reused.
    /// </summary>
    [Option(Description = "Optional. ID of an existing inventory session to load a new or edited file into, as returned by an earlier call (1-20 characters: letters, digits, '-' or '_'). Omit to create a new inventory; if the user already has an active session it is reused.")]
    public string? SessionId { get; set; }

    /// <summary>
    /// Gets or sets optional instructions passed to the skill with the invocation.
    /// </summary>
    [Option(Description = "Optional instructions for the inventory build, for example 'only include production servers'. Omit when the user gave none.")]
    public string? Message { get; set; }
}
