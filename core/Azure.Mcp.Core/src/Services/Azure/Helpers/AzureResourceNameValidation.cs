// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;

namespace Azure.Mcp.Core.Services.Azure.Helpers;

/// <summary>
/// Validates Azure resource names against Azure Resource Manager naming rules.
/// </summary>
public static class AzureResourceNameValidation
{
    /// <summary>
    /// The maximum length of an Azure resource group name, counted in UTF-16 code units.
    /// </summary>
    public const int MaxResourceGroupNameLength = 90;

    /// <summary>
    /// Determines whether <paramref name="value"/> is a valid Azure resource group name.
    /// </summary>
    /// <param name="value">The resource group name to validate.</param>
    /// <returns><see langword="true"/> when the value satisfies the Azure resource group naming rules.</returns>
    /// <remarks>
    /// Azure resource group names are 1-90 characters of letters or digits as defined by <see cref="char.IsLetterOrDigit(char)"/>,
    /// underscores, hyphens, periods, and parentheses, and cannot end with a period. See
    /// https://learn.microsoft.com/azure/azure-resource-manager/management/resource-name-rules#microsoftresources.
    /// Azure applies these rules per UTF-16 code unit, so a letter outside the Basic Multilingual Plane, which is
    /// encoded as a surrogate pair, is not a valid character and the length limit counts <see cref="string.Length"/>.
    /// Resource group names are interpolated into ARM resource IDs; a value outside these rules can add path segments,
    /// such as "rg1/../rg2", that URI normalization resolves to a different resource group.
    /// </remarks>
    public static bool IsValidResourceGroupName([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxResourceGroupNameLength || value[^1] == '.')
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!(char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or '(' or ')'))
            {
                return false;
            }
        }

        return true;
    }
}
