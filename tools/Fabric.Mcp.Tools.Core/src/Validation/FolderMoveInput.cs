// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core.Validation;

internal static class FolderMoveInput
{
    internal static void Validate(string? workspaceId, string? folderId, string? targetFolderId, ValidationResult validation)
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
        if (targetFolderId is not null)
        {
            if (!Guid.TryParse(targetFolderId, out var target) || target == Guid.Empty)
            {
                const string message = "--target-folder-id must be a nonempty UUID when supplied; omit it to use the workspace root.";
                validation.AddError(message, message);
            }
            else if (target == folder)
            {
                const string message = "--target-folder-id cannot identify the folder being moved.";
                validation.AddError(message, message);
            }
        }
    }
}
