// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Azure.Mcp.Core.Services.Azure.Helpers;

public static class ResourceGroupNameValidator
{
    // Count Unicode scalar values so a supplementary letter or digit counts once toward the 90-character limit.
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrEmpty(value) || value[^1] == '.')
        {
            return false;
        }

        var length = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (++length > 90 ||
                !(Rune.IsLetterOrDigit(rune) || rune.Value is '_' or '-' or '.' or '(' or ')'))
            {
                return false;
            }
        }

        return true;
    }
}
