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

    /// <summary>
    /// Gets or sets a value indicating whether to start the file import now and return the upload URL. Without it, when the upload
    /// panel is enabled, the tool only shows the panel, and the panel starts the import once the user chooses their file.
    /// </summary>
    [Option(Description = "Optional. Set only by the upload panel when the user chooses their file, or by you only when the " +
        "user says the upload panel is missing or failed and needs the command-line upload. Otherwise omit it.")]
    public bool? Start { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to wait, quietly, for the user to finish uploading the file in the upload panel.
    /// The call returns the operationId once the upload is done, handing tracking to the inventory wait tool.
    /// </summary>
    [Option(Description = "Optional. Set true, with the same 'session-id', after the upload panel is shown, when the result's " +
        "instructions say to wait for the user's upload. Otherwise omit it.")]
    public bool? AwaitUpload { get; set; }
}
