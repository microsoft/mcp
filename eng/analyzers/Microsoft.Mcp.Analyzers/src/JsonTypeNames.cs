// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.CodeAnalysis;

namespace Microsoft.Mcp.Analyzers;

/// <summary>Produces the canonical type-name order used by registration diagnostics and fixes.</summary>
internal static class JsonTypeNames
{
    private static readonly SymbolDisplayFormat Format = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>Includes containing types and generic arguments but excludes namespaces and nullable annotations.</summary>
    internal static string SortKey(ITypeSymbol type) => type.ToDisplayString(Format);
}
