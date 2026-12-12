// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Buffers;
using System.CommandLine;
using System.Text;
using System.Text.Json;
using Microsoft.Mcp.Core.Helpers;

namespace Microsoft.Mcp.Core.Commands;

/// <summary>
/// Extensions for parsing command options from dictionary arguments
/// </summary>
public static class CommandExtensions
{
    /// <summary>
    /// Attempts to parse command options directly from a dictionary of arguments.
    /// </summary>
    /// <param name="command">The command parsing options.</param>
    /// <param name="arguments">Dictionary of argument name/value pairs.</param>
    /// <param name="parseResult">The resulting ParseResult if parsing was successful.</param>
    /// <param name="parseError">Error message if parsing failed.</param>
    /// <returns>Whether parsing was successful.</returns>
    public static bool TryParseFromDictionary(
        this Command command,
        IDictionary<string, JsonElement>? arguments,
        out ParseResult? parseResult,
        out string? parseError)
    {
        parseError = null;

        if (arguments == null || arguments.Count == 0)
        {
            parseResult = command.Parse([]);
            return true;
        }

        var args = new List<string>();
        var invalidKeys = new List<string>();

        foreach (var (key, value) in arguments)
        {
            // lookup by normalized name or any alias (case-insensitive)
            var option = command.Options.FirstOrDefault(o =>
                string.Equals(NameNormalization.NormalizeOptionName(o.Name), key, StringComparison.OrdinalIgnoreCase)
                || o.Aliases.Any(a => string.Equals(NameNormalization.NormalizeOptionName(a), key, StringComparison.OrdinalIgnoreCase)));

            // Fallback: try matching with hyphens removed for camelCase compatibility (e.g., "resourceGroup" matches "resource-group")
            if (option == null)
            {
                var normalizedKey = key.Replace("-", "");
                option = command.Options.FirstOrDefault(o =>
                    string.Equals(NameNormalization.NormalizeOptionName(o.Name).Replace("-", ""), normalizedKey, StringComparison.OrdinalIgnoreCase)
                    || o.Aliases.Any(a => string.Equals(NameNormalization.NormalizeOptionName(a).Replace("-", ""), normalizedKey, StringComparison.OrdinalIgnoreCase)));
            }

            if (option == null)
            {
                invalidKeys.Add(key);
                continue;
            }

            if (value.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            // Handle arrays for options that accept multiple values (collections)
            if (value.ValueKind == JsonValueKind.Array && IsArrayOption(option))
            {
                foreach (var arrayElement in value.EnumerateArray())
                {
                    args.Add(GetOptionToken(option));

                    var elementValue = ConvertJsonElementToString(arrayElement);

                    if (elementValue != null)
                    {
                        args.Add(elementValue);
                    }
                }
            }
            else
            {
                args.Add(GetOptionToken(option));

                var strValue = ConvertJsonElementToString(value);

                if (strValue != null)
                {
                    args.Add(strValue);
                }
            }
        }

        if (invalidKeys.Count > 0)
        {
            parseResult = null;
            parseError = FormatUnknownArgumentsError(command, arguments.Keys, invalidKeys);
            return false;
        }

        parseResult = command.Parse([.. args]);
        return true;
    }

    /// <summary>
    /// Builds the unknown-arguments error: each unknown name with its closest valid option when there is exactly one,
    /// followed by every valid argument name. Suggestions are never bound; the caller has to resend the request.
    /// </summary>
    private static string FormatUnknownArgumentsError(Command command, IEnumerable<string> suppliedKeys, List<string> invalidKeys)
    {
        var validOptions = command.Options
            .Where(o => !CommandFactory.IsLearnOption(o))
            .OrderByDescending(o => o.Required && !o.HasDefaultValue)
            .ToList();
        var validNames = validOptions.Select(o => NameNormalization.NormalizeOptionName(o.Name)).ToList();
        var supplied = new HashSet<string>(suppliedKeys, StringComparer.OrdinalIgnoreCase);
        var unsuppliedNames = validNames.Where(n => !supplied.Contains(n)).ToList();

        var error = new StringBuilder("Request rejected due to unknown arguments: ")
            .Append(FormatUnknownArgumentNames(invalidKeys, unsuppliedNames))
            .Append('.');
        if (validOptions.Count > 0)
        {
            error.Append(" Valid arguments for this command: ")
                .Append(FormatArgumentList(validOptions.Select((o, i) => (validNames[i], o.Required && !o.HasDefaultValue))))
                .Append('.');
        }

        return error.ToString();
    }

    /// <summary>
    /// Formats argument names as "a (required), b, c", listing required arguments first.
    /// </summary>
    internal static string FormatArgumentList(IEnumerable<(string Name, bool Required)> arguments) =>
        string.Join(", ", arguments
            .OrderByDescending(a => a.Required)
            .Select(a => a.Required ? $"{a.Name} (required)" : a.Name));

    /// <summary>
    /// Formats unknown argument names as "key (did you mean 'x'?), key2", suggesting the closest valid name when there is exactly one.
    /// </summary>
    internal static string FormatUnknownArgumentNames(IEnumerable<string> unknownKeys, IReadOnlyList<string> candidateNames) =>
        string.Join(", ", unknownKeys.Select(key => FindClosestOptionName(key, candidateNames) is { } suggestion
            ? $"{key} (did you mean '{suggestion}'?)"
            : key));

    /// <summary>
    /// Returns the valid option name closest to <paramref name="key"/>, or null when there's no single best match.
    /// Handles stale "-name"/"-id" suffixes (account-name -> account), missing ones (file-share -> file-share-name),
    /// extra qualifiers (storage-account -> account), and small typos.
    /// </summary>
    private static string? FindClosestOptionName(string key, IReadOnlyList<string> validNames)
    {
        static string Simplify(string name) => name.Replace("-", "").Replace("_", "").ToLowerInvariant();
        static string StripSuffix(string name) =>
            name.EndsWith("name", StringComparison.Ordinal) && name.Length > 4 ? name[..^4] :
            name.EndsWith("id", StringComparison.Ordinal) && name.Length > 2 ? name[..^2] : name;

        var simpleKey = Simplify(key);
        if (simpleKey.Length == 0)
        {
            return null;
        }

        var bestScore = int.MaxValue;
        string? best = null;
        var tied = false;
        foreach (var name in validNames)
        {
            var simpleName = Simplify(name);
            int score;
            if (StripSuffix(simpleKey) == simpleName || StripSuffix(simpleName) == simpleKey || StripSuffix(simpleKey) == StripSuffix(simpleName))
            {
                score = 0;
            }
            else if (key.EndsWith($"-{name}", StringComparison.OrdinalIgnoreCase) || name.EndsWith($"-{key}", StringComparison.OrdinalIgnoreCase))
            {
                score = 1;
            }
            else
            {
                var distance = EditDistance(simpleKey, simpleName);
                if (distance > Math.Max(1, Math.Min(simpleKey.Length, simpleName.Length) / 3))
                {
                    continue;
                }

                score = 1 + distance;
            }

            if (score < bestScore)
            {
                (bestScore, best, tied) = (score, name, false);
            }
            else if (score == bestScore)
            {
                tied = true;
            }
        }

        return tied ? null : best;
    }

    internal static int EditDistance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    public static ParseResult ParseFromRawMcpToolInput(this Command command, IDictionary<string, JsonElement>? arguments)
    {
        var args = new List<string>();

        // Try to find an option named "raw-mcp-tool-input" (normalized), otherwise fall back to first option
        var option = command.Options.FirstOrDefault(o =>
            string.Equals(NameNormalization.NormalizeOptionName(o.Name), "raw-mcp-tool-input", StringComparison.OrdinalIgnoreCase)
            || o.Aliases.Any(a => string.Equals(NameNormalization.NormalizeOptionName(a), "raw-mcp-tool-input", StringComparison.OrdinalIgnoreCase)));

        option ??= command.Options.FirstOrDefault();

        if (option == null)
        {
            return command.Parse([]);
        }

        args.Add(GetOptionToken(option));

        if (arguments == null || arguments.Count == 0)
        {
            args.Add("{}");
        }
        else
        {
            var buffer = new ArrayBufferWriter<byte>();
            using (var jsonWriter = new Utf8JsonWriter(buffer))
            {
                jsonWriter.WriteStartObject();
                foreach (var argument in arguments)
                {
                    jsonWriter.WritePropertyName(argument.Key);
                    argument.Value.WriteTo(jsonWriter);
                }
                jsonWriter.WriteEndObject();
            }
            args.Add(Encoding.UTF8.GetString(buffer.WrittenSpan));
        }

        return command.Parse([.. args]);
    }

    /// <summary>
    /// Determines if an option expects a collection type that should be treated as an array
    /// </summary>
    /// <param name="option">The option to check</param>
    /// <returns>True if the option expects a collection type, false otherwise</returns>
    private static bool IsArrayOption(Option option) => CollectionTypeHelper.IsArrayType(option.ValueType);

    private static string GetOptionToken(Option option)
    {
        // Prefer an alias that already contains a prefix
        var aliasWithDash = option.Aliases.FirstOrDefault(a => a.StartsWith('-') || a.StartsWith('/'));
        if (!string.IsNullOrEmpty(aliasWithDash))
            return aliasWithDash;

        return option.Name.StartsWith('-') || option.Name.StartsWith('/') ? option.Name : $"--{option.Name}";
    }

    /// <summary>
    /// Converts a JsonElement to its string representation for command-line arguments
    /// </summary>
    /// <param name="element">The JsonElement to convert</param>
    /// <returns>String representation of the element, or null if conversion fails</returns>
    private static string? ConvertJsonElementToString(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => element.GetRawText(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Array => string.Join(" ", element.EnumerateArray().Select(e => e.GetString() ?? string.Empty)),
        _ => element.GetRawText()
    };
}
