// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Microsoft.Mcp.Analyzers;

internal static class JsonContextRules
{
    internal const string Category = "Serialization";

    internal static readonly DiagnosticDescriptor Options = Create("MCPJSON001", "Use standard context options",
        "Context '{0}' must declare CamelCase naming and WhenWritingNull omission");
    internal static readonly DiagnosticDescriptor Count = Create("MCPJSON002", "Use one context per assembly",
        "Assembly contains multiple JSON contexts: {0}");
    internal static readonly DiagnosticDescriptor FileName = Create("MCPJSON003", "Match context filename",
        "Context '{0}' must be declared in '{0}.cs'");
    internal static readonly DiagnosticDescriptor Order = Create("MCPJSON004", "Sort JSON registrations",
        "JsonSerializable registrations on '{0}' must be sorted by ordinal type name");
    internal static readonly DiagnosticDescriptor PropertyName = Create("MCPJSON005", "Remove redundant JSON property name",
        "JsonPropertyName on '{0}' repeats the context's camel-case naming");
    internal static readonly DiagnosticDescriptor Never = Create("MCPJSON006", "Remove redundant Never condition",
        "JsonIgnore(Never) on non-nullable property '{0}' does not change omission");
    internal static readonly DiagnosticDescriptor Null = Create("MCPJSON007", "Remove redundant null omission",
        "JsonIgnore(WhenWritingNull) on '{0}' repeats the context default");

    internal static ImmutableArray<DiagnosticDescriptor> All { get; } =
        [Options, Count, FileName, Order, PropertyName, Never, Null];

    private static DiagnosticDescriptor Create(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
            description: "Repository JSON serialization convention. Suppress intentional contract differences with a justification.");
}
