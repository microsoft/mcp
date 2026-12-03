// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Buffers;
using System.Text;

namespace Microsoft.Mcp.Core.Helpers;

/// <summary>
/// Provides escaping and sanitization utilities for Kusto Query Language (KQL)
/// strings and identifiers, preventing injection attacks when constructing
/// KQL queries with user-supplied values.
/// </summary>
public static class KqlSanitizer
{
    // Characters that must be escaped inside a non-verbatim KQL string literal.
    private static readonly SearchValues<char> s_charsRequiringEscape = SearchValues.Create("\\'\"\n\r");

    private const string MultiLineLiteralDelimiter = "```";

    /// <summary>
    /// Escapes a value for use inside a single-quoted, non-verbatim KQL string literal.
    /// Backslashes, quotes, and line breaks are backslash-escaped so the value round-trips exactly.
    /// Use this when interpolating a value into a KQL <c>where</c> clause, e.g.:
    /// <c>$"MyTable | where Name == '{KqlSanitizer.EscapeStringValue(name)}'"</c>
    /// </summary>
    /// <remarks>
    /// Doubling quotes (<c>''</c>) is only an escape in verbatim (<c>@'...'</c>) literals. In regular
    /// literals, <c>'a''b'</c> is two adjacent literals that concatenate to <c>ab</c>, and a trailing
    /// backslash would escape the closing quote. See
    /// https://learn.microsoft.com/kusto/query/scalar-data-types/string.
    /// </remarks>
    public static string EscapeStringValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var firstEscapeIndex = value.AsSpan().IndexOfAny(s_charsRequiringEscape);
        if (firstEscapeIndex < 0)
        {
            return value;
        }

        var builder = new StringBuilder(value.Length + 8);
        builder.Append(value, 0, firstEscapeIndex);
        for (var i = firstEscapeIndex; i < value.Length; i++)
        {
            switch (value[i])
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\'':
                    builder.Append("\\'");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                default:
                    builder.Append(value[i]);
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Wraps a KQL identifier (table name, column name, etc.) in bracket notation
    /// with proper escaping: <c>['identifier']</c>. This prevents injection when
    /// an identifier is supplied by user input.
    /// </summary>
    public static string EscapeIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"['{EscapeStringValue(identifier)}']";
    }

    /// <summary>
    /// Sanitizes KQL string literals by parsing each single-quoted literal and
    /// closing any literal left unterminated, so a crafted value cannot leave the
    /// quote context and inject KQL operators. Well-formed literals, including
    /// backslash escapes such as <c>\'</c> and <c>\\</c>, are preserved as written.
    /// Correctly skips double-quoted strings, verbatim strings (@'...', @"..."),
    /// multi-line strings (```...```), obfuscated strings (h'...', h@'...'),
    /// and line comments (//).
    /// </summary>
    public static string SanitizeStringLiterals(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var result = new StringBuilder(query.Length);
        var i = 0;

        while (i < query.Length)
        {
            // Handle multi-line string literals: ```...```. Their content has no escapes,
            // so copy them unchanged rather than scanning quotes or backslashes inside.
            if (query.AsSpan(i).StartsWith(MultiLineLiteralDelimiter, StringComparison.Ordinal))
            {
                var contentStart = i + MultiLineLiteralDelimiter.Length;
                var closing = query.IndexOf(MultiLineLiteralDelimiter, contentStart, StringComparison.Ordinal);
                var end = closing < 0 ? query.Length : closing + MultiLineLiteralDelimiter.Length;
                result.Append(query, i, end - i);
                i = end;
            }
            // Handle h prefix (obfuscated strings): h'...', h"...", h@'...', h@"..."
            else if ((query[i] == 'h' || query[i] == 'H') && i + 1 < query.Length &&
                (query[i + 1] == '\'' || query[i + 1] == '"' || query[i + 1] == '@'))
            {
                if (query[i + 1] == '@' && i + 2 < query.Length && (query[i + 2] == '\'' || query[i + 2] == '"'))
                {
                    // h@'...' or h@"..." — obfuscated verbatim string
                    var quoteChar = query[i + 2];
                    result.Append(query[i]);     // h
                    result.Append(query[i + 1]); // @
                    result.Append(query[i + 2]); // opening quote
                    i += 3;
                    SkipQuotedContent(query, result, ref i, quoteChar, allowBackslashEscapes: false);
                }
                else if (query[i + 1] == '\'' || query[i + 1] == '"')
                {
                    // h'...' or h"..." — obfuscated string
                    var quoteChar = query[i + 1];
                    result.Append(query[i]);     // h
                    result.Append(query[i + 1]); // opening quote
                    i += 2;
                    SkipQuotedContent(query, result, ref i, quoteChar, allowBackslashEscapes: true);
                }
                else
                {
                    result.Append(query[i]);
                    i++;
                }
            }
            // Handle @ prefix (verbatim strings): @'...', @"..."
            else if (query[i] == '@' && i + 1 < query.Length && (query[i + 1] == '\'' || query[i + 1] == '"'))
            {
                var quoteChar = query[i + 1];
                result.Append(query[i]);     // @
                result.Append(query[i + 1]); // opening quote
                i += 2;
                SkipQuotedContent(query, result, ref i, quoteChar, allowBackslashEscapes: false);
            }
            // Handle double-quoted strings: "..."
            else if (query[i] == '"')
            {
                result.Append(query[i]);
                i++;
                SkipQuotedContent(query, result, ref i, '"', allowBackslashEscapes: true);
            }
            // Handle line comments: // to end of line
            else if (query[i] == '/' && i + 1 < query.Length && query[i + 1] == '/')
            {
                while (i < query.Length && query[i] != '\n')
                {
                    result.Append(query[i]);
                    i++;
                }
            }
            // Handle single-quoted string literals — sanitize these
            else if (query[i] == '\'')
            {
                result.Append('\'');
                i++; // skip opening quote

                var terminated = false;
                while (i < query.Length)
                {
                    if (query[i] == '\\')
                    {
                        if (i + 1 < query.Length)
                        {
                            // Backslash escape (e.g. \' or \\): keep the pair intact
                            result.Append(query, i, 2);
                            i += 2;
                        }
                        else
                        {
                            // Dangling backslash would escape the closing quote we append below
                            result.Append("\\\\");
                            i++;
                        }
                    }
                    else if (query[i] == '\'' && i + 1 < query.Length && query[i + 1] == '\'')
                    {
                        // Doubled quote: adjacent literals that KQL concatenates; stay in string context
                        result.Append("''");
                        i += 2;
                    }
                    else if (query[i] == '\'')
                    {
                        // End of string literal
                        result.Append('\'');
                        i++;
                        terminated = true;
                        break;
                    }
                    else
                    {
                        result.Append(query[i]);
                        i++;
                    }
                }

                if (!terminated)
                {
                    result.Append('\'');
                }
            }
            else
            {
                result.Append(query[i]);
                i++;
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Copies characters from <paramref name="query"/> into <paramref name="result"/>
    /// until the matching closing <paramref name="quoteChar"/> is found.
    /// Doubled quotes are treated as escape sequences and preserved as-is. When
    /// <paramref name="allowBackslashEscapes"/> is <see langword="true"/> (non-verbatim
    /// literals), a backslash and the character after it are copied together so an
    /// escaped quote does not end the literal.
    /// </summary>
    private static void SkipQuotedContent(string query, StringBuilder result, ref int i, char quoteChar, bool allowBackslashEscapes)
    {
        while (i < query.Length)
        {
            if (allowBackslashEscapes && query[i] == '\\' && i + 1 < query.Length)
            {
                result.Append(query, i, 2);
                i += 2;
                continue;
            }

            result.Append(query[i]);
            if (query[i] == quoteChar)
            {
                i++;
                if (i < query.Length && query[i] == quoteChar)
                {
                    // Doubled quote escape — continue
                    result.Append(query[i]);
                    i++;
                }
                else
                {
                    break;
                }
            }
            else
            {
                i++;
            }
        }
    }
}
