// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure.Helpers;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.IoTHub.Commands;

// Shared option validation for IoT Hub commands.
internal static class IoTHubValidation
{
    public const string InvalidHubNameError =
        "--hub-name must be 3-50 characters long and contain only letters, numbers, or hyphens, and it cannot end with a hyphen.";

    public const string InvalidResourceGroupError =
        "--resource-group must be 1-90 characters long and contain only letters, digits, underscores, hyphens, periods, or parentheses, and it cannot end with a period.";

    public static void ValidateHubName(string hubName, ValidationResult validationResult)
    {
        if (!IsValidIoTHubName(hubName))
        {
            validationResult.AddError(InvalidHubNameError, InvalidHubNameError);
        }
    }

    // Hub and resource group names are interpolated into ARM resource IDs. A value outside the Azure naming rules can
    // add path segments, such as "rg1/../rg2", that URI normalization resolves to a different resource group.
    public static void ThrowIfInvalidResourceNames(string hubName, string resourceGroup)
    {
        if (!AzureResourceNameValidation.IsValidResourceGroupName(resourceGroup))
        {
            throw new ArgumentException(InvalidResourceGroupError, nameof(resourceGroup));
        }

        if (!IsValidIoTHubName(hubName))
        {
            throw new ArgumentException(InvalidHubNameError, nameof(hubName));
        }
    }

    public static bool IsValidIoTHubName(string value)
    {
        if (value.Length is < 3 or > 50 || value[^1] == '-')
        {
            return false;
        }

        foreach (var ch in value)
        {
            var isAlphaNumeric = (ch >= 'a' && ch <= 'z') ||
                                 (ch >= 'A' && ch <= 'Z') ||
                                 (ch >= '0' && ch <= '9');
            if (!isAlphaNumeric && ch != '-')
            {
                return false;
            }
        }

        return true;
    }
}
