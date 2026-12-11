// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core.Validation;

internal static class FolderUpdateInput
{
    internal static void Validate(string? workspaceId, string? folderId, string? displayName, ValidationResult validation)
    {
        if (!Guid.TryParse(workspaceId, out var workspace) || workspace == Guid.Empty)
        {
            const string message = "--workspace-id must be a nonempty UUID.";
            validation.AddError(message, message);
        }
        if (!Guid.TryParse(folderId, out var folder) || folder == Guid.Empty)
        {
            const string message = "--folder-id must be a nonempty UUID.";
            validation.AddError(message, message);
        }
        FolderDisplayName.Validate(displayName, validation);
    }
}
