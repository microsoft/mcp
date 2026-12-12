// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Microsoft.Mcp.Analyzers;

/// <summary>
/// Checks source-generated JSON contexts and their reachable models against the repository's serialization conventions.
/// </summary>
/// <remarks>
/// Context rules run once per compilation. Property rules report an attribute only when every known context that
/// serializes the property makes it redundant; uncertain contracts are excluded rather than guessed.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JsonContextAnalyzer() : DiagnosticAnalyzer
{
    private const string Serialization = "System.Text.Json.Serialization.";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => JsonContextRules.All;

    /// <inheritdoc />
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

    /// <summary>
    /// Checks each hand-authored context and collects the contexts that can reach each serializable property.
    /// </summary>
    /// <remarks>
    /// Shared properties are reported once after all owners have been collected. If traversal cannot establish a
    /// complete property graph, property diagnostics are skipped, but the independent context diagnostics remain valid.
    /// </remarks>
    private static void Analyze(CompilationAnalysisContext analysis, INamedTypeSymbol contextType)
    {
        var contexts = SourceTypes(analysis.Compilation.Assembly.GlobalNamespace)
            .Where(type => DerivesFrom(type, contextType) && Declaration(type) is not null)
            .OrderBy(type => type.ToDisplayString(), StringComparer.Ordinal).ToArray();
        var owners = new Dictionary<IPropertySymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        var ambiguousProperties = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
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
            var ambiguousVisited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            var activeTypes = new List<INamedTypeSymbol>();
            foreach (var registration in registrations)
            {
                if (Root(registration) is { } root)
                {
                    Visit(root, context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                        false, ref completePropertyGraph);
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
            if (ambiguousProperties.Contains(property))
            {
                continue;
            }
            var applicable = entry.Value.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            var options = applicable.Select(context => Attribute(context, "JsonSourceGenerationOptionsAttribute")).ToArray();
            // A context converter can change the contract; its effect on individual properties is unknown.
            if (options.Any(option => option?.NamedArguments.Any(argument =>
                argument.Key == "Converters" && argument.Value.Kind == TypedConstantKind.Array
                && !argument.Value.Values.IsDefaultOrEmpty) == true))
            {
                continue;
            }
            var name = Attribute(property, "JsonPropertyNameAttribute");
            if (name?.ConstructorArguments.FirstOrDefault().Value is string explicitName
                && !ContainsConsecutiveUppercase(property.Name)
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
                && IsNonNullableValueType(property)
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

    /// <summary>Associates a context with source-defined serialized properties reachable from a registered root.</summary>
    /// <remarks>
    /// <paramref name="visited" /> and <paramref name="ambiguousVisited" /> track constructed types reached
    /// through definite and ambiguous paths within one context, while
    /// <paramref name="activeTypes" /> detects potentially expanding generic definitions on the current path.
    /// Arrays, collection elements, dictionary values, explicitly included fields, and registered derived types are
    /// traversed. A graph that cannot be bounded sets <paramref name="completePropertyGraph" /> to false.
    /// </remarks>
    private static void Visit(ITypeSymbol type, INamedTypeSymbol context, HashSet<ITypeSymbol> visited,
        HashSet<ITypeSymbol> ambiguousVisited, List<INamedTypeSymbol> activeTypes,
        Dictionary<IPropertySymbol, List<INamedTypeSymbol>> owners, HashSet<IPropertySymbol> ambiguousProperties,
        bool ambiguousPath,
        ref bool completePropertyGraph)
    {
        if (!(ambiguousPath ? ambiguousVisited : visited).Add(type)
            || type.TypeKind == TypeKind.Error || Attribute(type, "JsonConverterAttribute") is not null)
        {
            return;
        }

        if (type is IArrayTypeSymbol array)
        {
            Visit(array.ElementType, context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                ambiguousPath, ref completePropertyGraph);
            return;
        }

        if (type is not INamedTypeSymbol named)
        {
            return;
        }

        if (IsCollection(named))
        {
            bool sourceCollection = named.Locations.Any(location => location.IsInSource);
            if (sourceCollection && !EnterType(named, activeTypes))
            {
                completePropertyGraph = false;
                return;
            }
            if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                Visit(named.TypeArguments[0], context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                    ambiguousPath, ref completePropertyGraph);
                return;
            }
            var contracts = named.AllInterfaces.Concat(new[] { named }).ToArray();
            var dictionary = contracts.FirstOrDefault(item =>
                item.OriginalDefinition.MetadataName is "IDictionary`2" or "IReadOnlyDictionary`2"
                && item.ContainingNamespace.ToDisplayString() == "System.Collections.Generic");
            if (dictionary is not null)
            {
                Visit(dictionary.TypeArguments[1], context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                    ambiguousPath, ref completePropertyGraph);
                if (sourceCollection)
                {
                    activeTypes.RemoveAt(activeTypes.Count - 1);
                }
                return;
            }
            foreach (var enumerable in contracts.Where(item =>
                item.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T))
            {
                Visit(enumerable.TypeArguments[0], context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                    ambiguousPath, ref completePropertyGraph);
            }
            if (sourceCollection)
            {
                activeTypes.RemoveAt(activeTypes.Count - 1);
            }
            return;
        }

        if (!named.Locations.Any(location => location.IsInSource)
            || !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, context.ContainingAssembly))
        {
            return;
        }

        // Expanding recursive generics have no finite owner graph; do not infer attribute redundancy.
        if (!EnterType(named, activeTypes))
        {
            completePropertyGraph = false;
            return;
        }

        foreach (var derived in named.GetAttributes().Where(attribute => IsAttribute(attribute, "JsonDerivedTypeAttribute")))
        {
            if (Root(derived) is { } derivedType)
            {
                Visit(derivedType, context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                    ambiguousPath, ref completePropertyGraph);
            }
        }

        var properties = Properties(named).Distinct<IPropertySymbol>(SymbolEqualityComparer.Default).ToArray();
        foreach (var group in properties.GroupBy(property => property.Name, StringComparer.Ordinal))
        {
            var definitions = group.Select(property => property.OriginalDefinition)
                .Distinct<IPropertySymbol>(SymbolEqualityComparer.Default).ToArray();
            if (definitions.Length > 1)
            {
                ambiguousProperties.UnionWith(definitions);
            }
        }
        foreach (var property in properties)
        {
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
            bool ambiguousProperty = ambiguousPath || ambiguousProperties.Contains(definition);
            if (ambiguousProperty)
            {
                ambiguousProperties.Add(definition);
            }
            if (!owners.TryGetValue(definition, out var contexts))
            {
                contexts = [];
                owners.Add(definition, contexts);
            }
            contexts.Add(context);
            Visit(property.Type, context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                ambiguousProperty, ref completePropertyGraph);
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
            Visit(field.Type, context, visited, ambiguousVisited, activeTypes, owners, ambiguousProperties,
                ambiguousPath, ref completePropertyGraph);
        }
        activeTypes.RemoveAt(activeTypes.Count - 1);
    }

    private static bool EnterType(INamedTypeSymbol type, List<INamedTypeSymbol> activeTypes)
    {
        // Identical types can recur through an ambiguous path. A different construction is safe
        // only when it is a proper part of each active construction of the same definition.
        if (activeTypes.Any(active => SymbolEqualityComparer.Default.Equals(active.OriginalDefinition, type.OriginalDefinition)
            && !SymbolEqualityComparer.Default.Equals(active, type)
            && !active.TypeArguments.Any(argument => ContainsType(argument, type))))
        {
            return false;
        }
        activeTypes.Add(type);
        return true;
    }

    private static bool ContainsType(ITypeSymbol candidate, ITypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(candidate, type)
        || candidate is IArrayTypeSymbol array && ContainsType(array.ElementType, type)
        || candidate is INamedTypeSymbol named && named.TypeArguments.Any(argument => ContainsType(argument, type));

    private static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Interface)
        {
            foreach (var current in new[] { type }.Concat(type.AllInterfaces)
                .Where(interfaceType => interfaceType.Locations.Any(location => location.IsInSource)))
            {
                foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
                {
                    yield return property;
                }
            }
            yield break;
        }
        for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                yield return property;
            }
        }
    }

    /// <summary>Determines whether the property is a value type that cannot contain null.</summary>
    /// <remarks>
    /// Reference-type annotations describe intent, not a runtime guarantee. Nullable value types
    /// and type parameters are also excluded.
    /// </remarks>
    private static bool IsNonNullableValueType(IPropertySymbol property) =>
        property.Type is INamedTypeSymbol { IsValueType: true } named
        && named.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T;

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

    /// <summary>Chooses a deterministic hand-authored declaration for diagnostics on a possibly partial context.</summary>
    /// <remarks>Generated files are excluded, then declarations are ordered by file path and source position.</remarks>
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

    /// <summary>Keeps explicit JSON names for properties with potentially ambiguous acronym spelling.</summary>
    private static bool ContainsConsecutiveUppercase(string name)
    {
        for (int index = 1; index < name.Length; index++)
        {
            if (char.IsUpper(name[index - 1]) && char.IsUpper(name[index]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Applies the leading-acronym camel-case rule used by <c>System.Text.Json</c>.</summary>
    /// <remarks>For example, <c>URLValue</c> becomes <c>urlValue</c>, not <c>uRLValue</c>.</remarks>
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

    /// <summary>Reports a diagnostic with the affected symbol and owning contexts for inventory tooling.</summary>
    /// <remarks>
    /// A positional record attribute is located on a constructor parameter, so its suppression target is the
    /// containing record rather than the synthesized property.
    /// </remarks>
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
