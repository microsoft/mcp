// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Microsoft.Mcp.Analyzers;

internal static class JsonContextFixes
{
    internal static bool CanFix(Diagnostic diagnostic) =>
        !diagnostic.IsSuppressed && diagnostic.Id is "MCPJSON003" or "MCPJSON004" or "MCPJSON005" or "MCPJSON007";

    internal static SourceText FixText(SyntaxTree tree, SemanticModel model, IEnumerable<Diagnostic> diagnostics)
    {
        var root = tree.GetRoot();
        var changes = new List<TextChange>();
        foreach (var diagnostic in diagnostics.Where(diagnostic => diagnostic.Id == "MCPJSON004"))
        {
            var declaration = root.FindToken(diagnostic.Location.SourceSpan.Start).Parent!
                .AncestorsAndSelf().OfType<TypeDeclarationSyntax>().First();
            var symbol = (INamedTypeSymbol)model.GetDeclaredSymbol(declaration)!;
            var attributes = symbol.GetAttributes()
                .Where(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonSerializableAttribute")
                .OrderBy(attribute => attribute.ApplicationSyntaxReference?.SyntaxTree.FilePath, StringComparer.Ordinal)
                .ThenBy(attribute => attribute.ApplicationSyntaxReference?.Span.Start).ToArray();
            if (attributes.Any(attribute => attribute.ApplicationSyntaxReference?.SyntaxTree != tree))
            {
                throw new InvalidOperationException($"Sort split registration declarations manually: {symbol.Name}");
            }
            var sorted = attributes.OrderBy(attribute => JsonTypeNames.SortKey((ITypeSymbol)attribute.ConstructorArguments[0].Value!), StringComparer.Ordinal).ToArray();
            for (int index = 0; index < attributes.Length; index++)
            {
                var target = attributes[index].ApplicationSyntaxReference!.GetSyntax();
                var replacement = sorted[index].ApplicationSyntaxReference!.GetSyntax();
                changes.Add(new TextChange(target.Span, tree.GetText().ToString(replacement.Span)));
            }
        }

        var removals = diagnostics.Where(diagnostic => diagnostic.Id is "MCPJSON005" or "MCPJSON007")
            .Select(diagnostic => root.FindNode(diagnostic.Location.SourceSpan).AncestorsAndSelf().OfType<AttributeSyntax>().First())
            .Distinct().ToArray();
        foreach (var listGroup in removals.GroupBy(attribute => (AttributeListSyntax)attribute.Parent!))
        {
            var list = listGroup.Key;
            if (listGroup.Count() == list.Attributes.Count)
            {
                // Remove an otherwise empty line, but retain documentation/comments and surrounding formatting.
                var text = tree.GetText();
                var startLine = text.Lines.GetLineFromPosition(list.SpanStart);
                var endLine = text.Lines.GetLineFromPosition(list.Span.End);
                bool standalone = string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(startLine.Start, list.SpanStart)))
                    && string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(list.Span.End, endLine.End)));
                var span = standalone ? TextSpan.FromBounds(startLine.Start, endLine.EndIncludingLineBreak) : list.Span;
                if (!standalone && span.End < text.Length && text[span.End] == ' ')
                {
                    span = TextSpan.FromBounds(span.Start, span.End + 1);
                }
                changes.Add(new TextChange(span, ""));
            }
            else
            {
                // Rebuild the list text so removed separators do not leave stray whitespace.
                var removed = new HashSet<AttributeSyntax>(listGroup);
                var remaining = list.Attributes.Where(attribute => !removed.Contains(attribute)).Select(attribute => attribute.ToString());
                string target = list.Target is null ? "" : list.Target.ToString() + " ";
                changes.Add(new TextChange(list.Span, "[" + target + string.Join(", ", remaining) + "]"));
            }
        }
        return tree.GetText().WithChanges(changes);
    }

    internal static string? RenamedFile(SyntaxTree tree, IEnumerable<Diagnostic> diagnostics)
    {
        var mismatch = diagnostics.FirstOrDefault(diagnostic => diagnostic.Id == "MCPJSON003");
        return mismatch is null ? null : tree.GetRoot().FindToken(mismatch.Location.SourceSpan.Start).ValueText + ".cs";
    }
}
