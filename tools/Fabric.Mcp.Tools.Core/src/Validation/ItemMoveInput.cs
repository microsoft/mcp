// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core.Validation;

internal static class ItemMoveInput
{
    internal static void Validate(string? workspaceId, string? itemId, string? targetFolderId, ValidationResult validation)
    {
        if (!Guid.TryParse(workspaceId, out var workspace) || workspace == Guid.Empty)
        {
            const string message = "--workspace-id must be a nonempty UUID.";
            validation.AddError(message, message);
        }
        if (!Guid.TryParse(itemId, out var item) || item == Guid.Empty)
        {
            const string message = "--item-id must be a nonempty UUID.";
            validation.AddError(message, message);
        }
        if (targetFolderId is not null && (!Guid.TryParse(targetFolderId, out var target) || target == Guid.Empty))
        {
            const string message = "--target-folder-id must be a nonempty UUID when supplied; omit it to use the workspace root.";
            validation.AddError(message, message);
        }
    }
}
