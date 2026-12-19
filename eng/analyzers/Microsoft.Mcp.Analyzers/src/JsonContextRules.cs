// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Microsoft.Mcp.Analyzers;

/// <summary>Defines the diagnostic IDs and metadata used by builds, suppressions, and inventory tooling.</summary>
/// <remarks>
/// Rules are disabled by default so each area can enable individual IDs through EditorConfig as it migrates.
/// Add new descriptors to <see cref="All" /> and the analyzer release notes.
/// </remarks>
internal static class JsonContextRules
{
    internal const string Category = "Serialization";
    private const string DocumentationUrl = "https://github.com/microsoft/mcp/blob/main/eng/analyzers/Microsoft.Mcp.Analyzers/README.md";

    internal static readonly DiagnosticDescriptor Options = Create("MSMCPJSON001", "Use standard context options",
        "Context '{0}' must declare CamelCase naming and WhenWritingNull omission",
        "Declare both options explicitly so generated JSON uses the repository's naming and null-omission conventions.");
    internal static readonly DiagnosticDescriptor Count = Create("MSMCPJSON002", "Use one context per assembly",
        "Assembly contains multiple JSON contexts: {0}",
        "Group registrations into one context per assembly. Each context is reported separately so intentional differences can be suppressed locally.");
    internal static readonly DiagnosticDescriptor FileName = Create("MSMCPJSON003", "Match context filename",
        "Context '{0}' must be declared in '{0}.cs'",
        "The selected hand-authored context declaration must be in a file named after the context type.");
    internal static readonly DiagnosticDescriptor Order = Create("MSMCPJSON004", "Sort JSON registrations",
        "JsonSerializable registrations on '{0}' must be sorted by ordinal type name",
        "Sort registrations by ordinal resolved type name, including containing types and generic arguments but excluding namespaces.");
    internal static readonly DiagnosticDescriptor PropertyName = Create("MSMCPJSON005", "Remove redundant JSON property name",
        "JsonPropertyName on '{0}' repeats the context's camel-case naming",
        "A property name attribute is redundant when it matches the camel-case name and every context that serializes the property uses that naming policy. Properties containing consecutive uppercase characters are exempt.");
    internal static readonly DiagnosticDescriptor Never = Create("MSMCPJSON006", "Remove redundant Never condition",
        "JsonIgnore(Never) on non-nullable value property '{0}' does not change omission",
        "Never is redundant for a non-nullable value property when every owning context omits nulls and does not ignore read-only properties.");
    internal static readonly DiagnosticDescriptor Null = Create("MSMCPJSON007", "Remove redundant null omission",
        "JsonIgnore(WhenWritingNull) on '{0}' repeats the context default",
        "A property-level null-omission condition is redundant when every owning context already uses it and does not ignore read-only properties.");

    internal static ImmutableArray<DiagnosticDescriptor> All { get; } =
        [Options, Count, FileName, Order, PropertyName, Never, Null];

    private static DiagnosticDescriptor Create(string id, string title, string message, string description) =>
        new(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: false,
            description: description, helpLinkUri: DocumentationUrl);
}
