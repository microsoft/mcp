// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Microsoft.Mcp.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JsonContextAnalyzer() : DiagnosticAnalyzer
{
    private const string Serialization = "System.Text.Json.Serialization.";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => JsonContextRules.All;

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(analysis =>
        {
            var contextType = analysis.Compilation.GetTypeByMetadataName(Serialization + "JsonSerializerContext");
            if (contextType is null)
            {
                return;
            }

            Analyze(analysis, contextType);
        });
    }

    private static void Analyze(CompilationAnalysisContext analysis, INamedTypeSymbol contextType)
    {
        var contexts = SourceTypes(analysis.Compilation.Assembly.GlobalNamespace)
            .Where(type => DerivesFrom(type, contextType) && Declaration(type) is not null)
            .OrderBy(type => type.ToDisplayString(), StringComparer.Ordinal).ToArray();
        var owners = new Dictionary<IPropertySymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        bool completePropertyGraph = true;
        foreach (var context in contexts)
        {
            analysis.CancellationToken.ThrowIfCancellationRequested();
            var declaration = Declaration(context)!;
            var options = Attribute(context, "JsonSourceGenerationOptionsAttribute");
            if (!HasValue(options, "PropertyNamingPolicy", 1) || !HasValue(options, "DefaultIgnoreCondition", 3))
            {
                Report(analysis, JsonContextRules.Options, context, declaration.Identifier.GetLocation(), [context], context.Name);
            }

            if (contexts.Length > 1)
            {
                Report(analysis, JsonContextRules.Count, context, declaration.Identifier.GetLocation(), [context],
                    string.Join(", ", contexts.Select(type => type.Name)));
            }

            if (!string.Equals(Path.GetFileNameWithoutExtension(declaration.SyntaxTree.FilePath), context.Name, StringComparison.Ordinal))
            {
                Report(analysis, JsonContextRules.FileName, context, declaration.Identifier.GetLocation(), [context], context.Name);
            }

            var registrations = context.GetAttributes()
                .Where(attribute => IsAttribute(attribute, "JsonSerializableAttribute"))
                .OrderBy(attribute => attribute.ApplicationSyntaxReference?.SyntaxTree.FilePath, StringComparer.Ordinal)
                .ThenBy(attribute => attribute.ApplicationSyntaxReference?.Span.Start)
                .ToArray();
            var names = registrations.Select(attribute => Root(attribute) is { } type ? JsonTypeNames.SortKey(type) : null).ToArray();
            if (names.All(name => name is not null) && !names.SequenceEqual(names.OrderBy(name => name, StringComparer.Ordinal)))
            {
                Report(analysis, JsonContextRules.Order, context, declaration.Identifier.GetLocation(), [context], context.Name);
            }

            var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            var activeDefinitions = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var registration in registrations)
            {
                if (Root(registration) is { } root)
                {
                    Visit(root, context, visited, activeDefinitions, owners, ref completePropertyGraph);
                }
            }
        }

        if (!completePropertyGraph)
        {
            return;
        }

        foreach (var entry in owners.OrderBy(entry => entry.Key.ToDisplayString(), StringComparer.Ordinal))
        {
            var property = entry.Key;
            var applicable = entry.Value.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            var options = applicable.Select(context => Attribute(context, "JsonSourceGenerationOptionsAttribute")).ToArray();
            if (options.Any(option => option?.NamedArguments.Any(argument =>
                argument.Key == "Converters" && argument.Value.Kind == TypedConstantKind.Array
                && !argument.Value.Values.IsDefaultOrEmpty) == true))
            {
                continue;
            }
            var name = Attribute(property, "JsonPropertyNameAttribute");
            if (name?.ConstructorArguments.FirstOrDefault().Value is string explicitName
                && explicitName == CamelCase(property.Name)
                && options.All(option => HasValue(option, "PropertyNamingPolicy", 1)))
            {
                Report(analysis, JsonContextRules.PropertyName, property, AttributeLocation(name), applicable, property.Name);
            }

            var ignore = Attribute(property, "JsonIgnoreAttribute");
            if (ignore is null)
            {
                continue;
            }

            // Never also overrides IgnoreReadOnlyProperties and WhenWritingDefault, so do not flag those contracts.
            if (HasValue(ignore, "Condition", 0)
                && IsNonNullable(property)
                && options.All(option => HasValue(option, "DefaultIgnoreCondition", 3)
                    && !HasValue(option, "IgnoreReadOnlyProperties", true)))
            {
                Report(analysis, JsonContextRules.Never, property, AttributeLocation(ignore), applicable, property.Name);
            }

            if (HasValue(ignore, "Condition", 3)
                && options.All(option => HasValue(option, "DefaultIgnoreCondition", 3)
                    && !HasValue(option, "IgnoreReadOnlyProperties", true)))
            {
                Report(analysis, JsonContextRules.Null, property, AttributeLocation(ignore), applicable, property.Name);
            }
        }
    }

    private static void Visit(ITypeSymbol type, INamedTypeSymbol context, HashSet<ITypeSymbol> visited,
        HashSet<ITypeSymbol> activeDefinitions, Dictionary<IPropertySymbol, List<INamedTypeSymbol>> owners,
        ref bool completePropertyGraph)
    {
        if (!visited.Add(type) || type.TypeKind == TypeKind.Error || Attribute(type, "JsonConverterAttribute") is not null)
        {
            return;
        }

        if (type is IArrayTypeSymbol array)
        {
            Visit(array.ElementType, context, visited, activeDefinitions, owners, ref completePropertyGraph);
            return;
        }

        if (type is not INamedTypeSymbol named)
        {
            return;
        }

        if (IsCollection(named))
        {
            bool sourceCollection = named.Locations.Any(location => location.IsInSource);
            if (sourceCollection && !activeDefinitions.Add(named.OriginalDefinition))
            {
                completePropertyGraph = false;
                return;
            }
            if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                Visit(named.TypeArguments[0], context, visited, activeDefinitions, owners, ref completePropertyGraph);
                return;
            }
            var contracts = named.AllInterfaces.Concat(new[] { named }).ToArray();
            var dictionary = contracts.FirstOrDefault(item =>
                item.OriginalDefinition.MetadataName is "IDictionary`2" or "IReadOnlyDictionary`2"
                && item.ContainingNamespace.ToDisplayString() == "System.Collections.Generic");
            if (dictionary is not null)
            {
                Visit(dictionary.TypeArguments[1], context, visited, activeDefinitions, owners, ref completePropertyGraph);
                if (sourceCollection)
                {
                    activeDefinitions.Remove(named.OriginalDefinition);
                }
                return;
            }
            foreach (var enumerable in contracts.Where(item =>
                item.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T))
            {
                Visit(enumerable.TypeArguments[0], context, visited, activeDefinitions, owners, ref completePropertyGraph);
            }
            if (sourceCollection)
            {
                activeDefinitions.Remove(named.OriginalDefinition);
            }
            return;
        }

        if (!named.Locations.Any(location => location.IsInSource)
            || !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, context.ContainingAssembly))
        {
            return;
        }

        // Expanding recursive generics have no finite owner graph; do not infer attribute redundancy.
        if (!activeDefinitions.Add(named.OriginalDefinition))
        {
            completePropertyGraph = false;
            return;
        }

        foreach (var derived in named.GetAttributes().Where(attribute => IsAttribute(attribute, "JsonDerivedTypeAttribute")))
        {
            if (Root(derived) is { } derivedType)
            {
                Visit(derivedType, context, visited, activeDefinitions, owners, ref completePropertyGraph);
            }
        }

        var propertyNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in Properties(named))
        {
            if (!propertyNames.Add(property.Name))
            {
                continue;
            }
            if (property.IsStatic || property.IsIndexer || property.GetMethod is null
                || (property.GetMethod.DeclaredAccessibility != Accessibility.Public && Attribute(property, "JsonIncludeAttribute") is null)
                || Attribute(property, "JsonConverterAttribute") is not null
                || Attribute(property, "JsonExtensionDataAttribute") is not null)
            {
                continue;
            }

            var ignore = Attribute(property, "JsonIgnoreAttribute");
            if (ignore is not null && (!ignore.NamedArguments.Any(argument => argument.Key == "Condition") || HasValue(ignore, "Condition", 1)))
            {
                continue;
            }

            var definition = property.OriginalDefinition;
            if (!owners.TryGetValue(definition, out var contexts))
            {
                contexts = [];
                owners.Add(definition, contexts);
            }
            contexts.Add(context);
            Visit(property.Type, context, visited, activeDefinitions, owners, ref completePropertyGraph);
        }
        foreach (var field in Fields(named))
        {
            if (field.IsStatic || field.IsImplicitlyDeclared
                || !(Attribute(field, "JsonIncludeAttribute") is not null
                    || (field.DeclaredAccessibility == Accessibility.Public
                        && HasValue(Attribute(context, "JsonSourceGenerationOptionsAttribute"), "IncludeFields", true)))
                || Attribute(field, "JsonConverterAttribute") is not null
                || Attribute(field, "JsonExtensionDataAttribute") is not null)
            {
                continue;
            }
            var ignore = Attribute(field, "JsonIgnoreAttribute");
            if (ignore is not null && (!ignore.NamedArguments.Any(argument => argument.Key == "Condition") || HasValue(ignore, "Condition", 1)))
            {
                continue;
            }
            Visit(field.Type, context, visited, activeDefinitions, owners, ref completePropertyGraph);
        }
        activeDefinitions.Remove(named.OriginalDefinition);
    }

    private static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                yield return property;
            }
        }
    }

    private static bool IsNonNullable(IPropertySymbol property) =>
        property.Type.TypeKind is not (TypeKind.TypeParameter or TypeKind.Dynamic) && (property.Type.IsValueType
            ? property.Type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
            : property.NullableAnnotation == NullableAnnotation.NotAnnotated
                && !property.GetAttributes().Concat(property.GetMethod?.GetReturnTypeAttributes() ?? [])
                    .Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.MaybeNullAttribute"));

    private static IEnumerable<IFieldSymbol> Fields(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            foreach (var field in current.GetMembers().OfType<IFieldSymbol>())
            {
                yield return field;
            }
        }
    }

    private static bool IsCollection(INamedTypeSymbol type) =>
        type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T or SpecialType.System_Collections_Generic_IEnumerable_T
        || type.AllInterfaces.Any(item => item.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);

    private static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamedTypeSymbol type)
            {
                yield return type;
                foreach (var nested in SourceTypes(type))
                {
                    yield return nested;
                }
            }
            else if (member is INamespaceSymbol ns)
            {
                foreach (var nested in SourceTypes(ns))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol target)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, target))
            {
                return true;
            }
        }
        return false;
    }

    private static TypeDeclarationSyntax? Declaration(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .Where(declaration => !IsGenerated(declaration.SyntaxTree))
            .OrderBy(declaration => declaration.SyntaxTree.FilePath, StringComparer.Ordinal)
            .ThenBy(declaration => declaration.SpanStart).FirstOrDefault();

    private static bool IsGenerated(SyntaxTree tree) =>
        tree.FilePath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
        || tree.FilePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
        || tree.GetRoot().GetLeadingTrivia().ToFullString().IndexOf("<auto-generated", StringComparison.OrdinalIgnoreCase) >= 0;

    private static AttributeData? Attribute(ISymbol symbol, string name) =>
        symbol.GetAttributes().FirstOrDefault(attribute => IsAttribute(attribute, name));

    private static bool IsAttribute(AttributeData attribute, string name) =>
        attribute.AttributeClass?.ToDisplayString() == Serialization + name;

    private static bool HasValue(AttributeData? attribute, string name, object value) =>
        attribute is not null && attribute.NamedArguments.Any(argument => argument.Key == name && Equals(argument.Value.Value, value));

    private static ITypeSymbol? Root(AttributeData attribute) =>
        attribute.ConstructorArguments.FirstOrDefault().Value as ITypeSymbol;

    private static Location AttributeLocation(AttributeData attribute) =>
        attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;

    private static string CamelCase(string name)
    {
        var chars = name.ToCharArray();
        for (int index = 0; index < chars.Length && char.IsUpper(chars[index]); index++)
        {
            if (index > 0 && index + 1 < chars.Length && !char.IsUpper(chars[index + 1]))
            {
                break;
            }
            chars[index] = char.ToLowerInvariant(chars[index]);
        }
        return new string(chars);
    }

    private static void Report(CompilationAnalysisContext analysis, DiagnosticDescriptor rule, ISymbol symbol,
        Location location, IEnumerable<INamedTypeSymbol> contexts, params object[] arguments)
    {
        var properties = ImmutableDictionary<string, string?>.Empty
            .Add("SymbolId", symbol.GetDocumentationCommentId())
            // Positional record attribute locations belong to constructor parameters, not synthesized properties.
            .Add("SuppressionId", symbol is IPropertySymbol property
                && location.SourceTree?.GetRoot().FindNode(location.SourceSpan).AncestorsAndSelf().OfType<ParameterSyntax>().Any() == true
                    ? property.ContainingType.GetDocumentationCommentId() : symbol.GetDocumentationCommentId())
            .Add("Contexts", string.Join(";", contexts.Select(context => context.ToDisplayString()).OrderBy(name => name, StringComparer.Ordinal)));
        analysis.ReportDiagnostic(Diagnostic.Create(rule, location, properties, arguments));
    }
}
