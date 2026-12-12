// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Inventory;

/// <summary>
/// Options for the inventory wait command.
/// </summary>
public sealed class WaitInventoryOptions
{
    /// <summary>
    /// Gets or sets the inventory session ID.
    /// </summary>
    [Option(Description = "Required. ID of the inventory session (sessionId) returned when the inventory was created or updated.")]
    public string? SessionId { get; set; }

    /// <summary>
    /// Gets or sets the operation ID.
    /// </summary>
    [Option(Description = "ID of the inventory operation (operationId, a GUID) returned when the inventory was created or " +
        "updated. Omit it only after the user uploaded their file in the upload panel, which returns no operationId to you; the " +
        "server then finds the operation from 'session-id'.")]
    public string? OperationId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the operation is a text-only change or question from the inventory update tool.
    /// </summary>
    [Option(Description = "Optional. Set true when tracking a text-only change or question started by the inventory update tool; " +
        "omit it for an inventory started from a file.")]
    public bool? TextOnly { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the upload panel is reporting that it finished uploading the operation's file.
    /// </summary>
    [Option(Description = "Optional. Set only by the upload panel once the file is uploaded; never set it yourself.")]
    public bool? Uploaded { get; set; }
}
