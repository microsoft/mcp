// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core.Validation;

internal static class ItemUpdateInputValidator
{
    internal static void Validate(
        string? workspaceId,
        string? itemId,
        string? displayName,
        string? description,
        ValidationResult validationResult)
    {
        if (!Guid.TryParse(workspaceId, out var workspaceGuid) || workspaceGuid == Guid.Empty)
        {
            const string message = "--workspace-id must be a nonempty UUID.";
            validationResult.AddError(message, message);
        }

        if (!Guid.TryParse(itemId, out var itemGuid) || itemGuid == Guid.Empty)
        {
            const string message = "--item-id must be a nonempty UUID.";
            validationResult.AddError(message, message);
        }

        if (displayName is null && description is null)
        {
            const string message = "Provide at least one of --display-name or --description.";
            validationResult.AddError(message, message);
        }

        if (displayName is not null && string.IsNullOrWhiteSpace(displayName))
        {
            const string message = "--display-name must not be empty or whitespace.";
            validationResult.AddError(message, message);
        }

        if (description is { Length: > 256 })
        {
            const string message = "--description must not exceed 256 characters.";
            validationResult.AddError(message, message);
        }
    }
}
