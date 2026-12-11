// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.DeviceProvisioning.Commands;

internal static class DeviceProvisioningInputValidator
{
    public static void ValidateServiceName(
        string value,
        ValidationResult validationResult)
    {
        if (!string.IsNullOrEmpty(value) &&
            value.Length is >= 3 and <= 64 &&
            value[0] != '-' &&
            value[^1] != '-' &&
            value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-'))
        {
            return;
        }

        var message = "--service must be 3-64 characters long, contain only letters, numbers, or hyphens, and start and end with a letter or number.";
        validationResult.AddError(message, message);
    }

    public static void ValidateOptionalIdentifier(
        string optionName,
        string? value,
        ValidationResult validationResult)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!IsValidIdentifier(value))
        {
            var message = $"{optionName} must be at most 128 characters, use letters, numbers, '.', '_', '-', or ':', and start and end with a letter or number.";
            validationResult.AddError(message, message);
        }
    }

    public static void ValidateRequiredIdentifier(
        string optionName,
        string? value,
        ValidationResult validationResult)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !IsValidIdentifier(value))
        {
            var message = $"{optionName} values must be 1-128 characters long, use letters, numbers, '.', '_', '-', or ':', and start and end with a letter or number.";
            validationResult.AddError(message, message);
        }
    }

    private static bool IsValidIdentifier(string value) =>
        value.Length <= 128 &&
        char.IsAsciiLetterOrDigit(value[0]) &&
        char.IsAsciiLetterOrDigit(value[^1]) &&
        value.All(ch =>
            char.IsAsciiLetterOrDigit(ch) ||
            ch is '.' or '_' or '-' or ':');
}
