// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Microsoft.Mcp.Analyzers;

/// <summary>Applies opt-in inventory fixes; this is not an IDE code-fix provider.</summary>
internal static class JsonContextFixes
{
    /// <summary>Identifies supported diagnostics while preserving explicit suppressions.</summary>
    internal static bool CanFix(Diagnostic diagnostic) =>
        !diagnostic.IsSuppressed && diagnostic.Id is "MSMCPJSON003" or "MSMCPJSON004" or "MSMCPJSON005" or "MSMCPJSON007";

    /// <summary>Applies registration-order and redundant-attribute edits to one source tree.</summary>
    /// <remarks>Registrations split across source trees require a manual sort; filename changes are handled separately.</remarks>
    internal static SourceText FixText(SyntaxTree tree, SemanticModel model, IEnumerable<Diagnostic> diagnostics)
    {
        var root = tree.GetRoot();
        var changes = new List<TextChange>();
        foreach (var diagnostic in diagnostics.Where(diagnostic => diagnostic.Id == "MSMCPJSON004"))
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
            var declarations = attributes.Select(attribute =>
                    attribute.ApplicationSyntaxReference!.GetSyntax().Ancestors().OfType<TypeDeclarationSyntax>().First())
                .ToArray();
            if (declarations.Any(declaration => declaration.Span != declarations[0].Span))
            {
                throw new InvalidOperationException($"Sort registrations across partial declarations manually: {symbol.Name}");
            }
            var first = attributes[0].ApplicationSyntaxReference!.GetSyntax();
            var last = attributes[attributes.Length - 1].ApplicationSyntaxReference!.GetSyntax();
            var firstList = (AttributeListSyntax)first.Parent!;
            var lastList = (AttributeListSyntax)last.Parent!;
            var registrationSpan = TextSpan.FromBounds(firstList.FullSpan.Start, lastList.FullSpan.End);
            if (root.DescendantTrivia(registrationSpan, descendIntoTrivia: true).Any(trivia =>
                trivia.IsDirective
                || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)))
            {
                throw new InvalidOperationException($"Sort registrations with comments or directives manually: {symbol.Name}");
            }
            var sorted = attributes.OrderBy(attribute => JsonTypeNames.SortKey((ITypeSymbol)attribute.ConstructorArguments[0].Value!), StringComparer.Ordinal).ToArray();
            for (int index = 0; index < attributes.Length; index++)
            {
                var target = attributes[index].ApplicationSyntaxReference!.GetSyntax();
                var replacement = sorted[index].ApplicationSyntaxReference!.GetSyntax();
                changes.Add(new TextChange(target.Span, tree.GetText().ToString(replacement.Span)));
            }
        }

        var removals = diagnostics.Where(diagnostic => diagnostic.Id is "MSMCPJSON005" or "MSMCPJSON007")
            .Select(diagnostic => root.FindNode(diagnostic.Location.SourceSpan).AncestorsAndSelf().OfType<AttributeSyntax>().First())
            .Distinct().ToArray();
        foreach (var listGroup in removals.GroupBy(attribute => (AttributeListSyntax)attribute.Parent!))
        {
            var list = listGroup.Key;
            if (list.DescendantTrivia(descendIntoTrivia: true).Any(trivia =>
                list.Span.Contains(trivia.Span) && (trivia.IsDirective
                    || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                    || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))))
            {
                throw new InvalidOperationException("Remove attributes containing comments or directives manually.");
            }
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

    /// <summary>Returns the expected context filename when the tree has a filename diagnostic.</summary>
    internal static string? RenamedFile(SyntaxTree tree, IEnumerable<Diagnostic> diagnostics)
    {
        var mismatch = diagnostics.FirstOrDefault(diagnostic => diagnostic.Id == "MSMCPJSON003");
        return mismatch is null ? null : tree.GetRoot().FindToken(mismatch.Location.SourceSpan.Start).ValueText + ".cs";
    }
}
