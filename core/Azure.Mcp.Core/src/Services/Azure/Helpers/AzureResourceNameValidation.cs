// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Azure.Mcp.Core.Services.Azure.Helpers;

/// <summary>
/// Validates Azure resource names against Azure Resource Manager naming rules.
/// </summary>
public static class AzureResourceNameValidation
{
    /// <summary>
    /// The maximum length of an Azure resource group name, counted in Unicode scalar values (runes).
    /// </summary>
    public const int MaxResourceGroupNameLength = 90;

    /// <summary>
    /// Determines whether <paramref name="value"/> is a valid Azure resource group name.
    /// </summary>
    /// <param name="value">The resource group name to validate.</param>
    /// <returns><see langword="true"/> when the value satisfies the Azure resource group naming rules.</returns>
    /// <remarks>
    /// Azure resource group names are 1-90 characters of letters or digits as defined by <see cref="Rune.IsLetterOrDigit"/>,
    /// underscores, hyphens, periods, and parentheses, and cannot end with a period. The length is counted in Unicode
    /// runes rather than UTF-16 code units, so letters outside the Basic Multilingual Plane are accepted and count once.
    /// Resource group names are interpolated into ARM resource IDs; a value outside these rules can add path segments,
    /// such as "rg1/../rg2", that URI normalization resolves to a different resource group.
    /// </remarks>
    public static bool IsValidResourceGroupName([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrEmpty(value) || value[^1] == '.')
        {
            return false;
        }

        var length = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (++length > MaxResourceGroupNameLength ||
                !(Rune.IsLetterOrDigit(rune) || rune.Value is '_' or '-' or '.' or '(' or ')'))
            {
                return false;
            }
        }

        return true;
    }
}
