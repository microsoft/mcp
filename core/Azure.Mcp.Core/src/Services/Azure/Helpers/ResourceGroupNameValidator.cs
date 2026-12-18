// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;

namespace Azure.Mcp.Core.Services.Azure.Helpers;

public static class ResourceGroupNameValidator
{
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 90 || value[^1] == '.')
        {
            return false;
        }

        // ARM rejects supplementary letters and digits, so validate individual UTF-16 code units.
        foreach (var ch in value)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '_' or '-' or '.' or '(' or ')'))
            {
                return false;
            }
        }

        return true;
    }
}
