// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Inventory;

/// <summary>
/// Options for the inventory upload command, which starts the file import on a session the create tool already prepared.
/// </summary>
public sealed class UploadInventoryOptions
{
    /// <summary>
    /// Gets or sets the inventory session returned by the inventory create tool.
    /// </summary>
    [Option(Description = "Required. The 'sessionId' returned by the latest inventory create result, unchanged.")]
    public string? SessionId { get; set; }

    /// <summary>
    /// Gets or sets optional instructions passed to the skill with the invocation.
    /// </summary>
    [Option(Description = "Optional. The same 'message' passed to the inventory create tool, if any. Omit when there was none.")]
    public string? Message { get; set; }
}
