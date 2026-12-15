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
    /// Gets or sets the customer's discovery files the agent found in the user's Microsoft 365, one per line, shown in the panel.
    /// </summary>
    [Option(Description = "Optional. The customer's discovery files you found before this call, one file per line, each line " +
        "'<file name> | <https link to the file> | <chat, channel, email or folder name>, shared by <person>', with ' | no access' added at the end for a file you can see was shared but cannot open. The upload " +
        "panel lists them so the user can download one and choose it. Omit when you found none.")]
    public string? FoundFiles { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to only report whether the session's file is already uploaded, changing nothing.
    /// The upload panel sets it when the host shows the panel again, so it does not offer the file picker a second time.
    /// </summary>
    [Option(Description = "Never set this yourself. Set only by the upload panel.")]
    public bool? Status { get; set; }
}
