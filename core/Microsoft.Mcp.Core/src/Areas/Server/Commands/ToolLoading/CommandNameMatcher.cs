// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

/// <summary>
/// Matches a requested command name against the command names a tool exposes, such as "storage_blob_get".
/// </summary>
internal static class CommandNameMatcher
{
    private static readonly char[] s_separators = [' ', '_', '-'];

    // Verbs that callers commonly use interchangeably. Each verb belongs to at most one group.
    private static readonly string[][] s_verbGroups =
    [
        ["get", "list", "show", "describe", "read", "view", "fetch", "retrieve"],
        ["create", "add", "new"],
        ["delete", "remove", "del"],
        ["set", "update", "put", "modify"],
    ];

    private const double MinimumSuggestionScore = 0.5;
    private const double TieTolerance = 0.02;

    /// <summary>
    /// Returns the single available name that differs from <paramref name="requested"/> only in formatting: case,
    /// space/underscore/hyphen separators, and whether the namespace prefix is included. Returns null when no name
    /// or more than one name matches, so a request is never resolved to a command the caller didn't name.
    /// </summary>
    public static string? FindFormattingVariant(string namespaceName, string requested, IEnumerable<string> availableNames)
    {
        var target = Normalize(requested);
        if (target.Length == 0)
        {
            return null;
        }

        var prefix = Normalize(namespaceName) + "_";
        string? match = null;
        foreach (var name in availableNames.Distinct(StringComparer.Ordinal))
        {
            var normalized = Normalize(name);
            if (normalized == target || normalized == prefix + target || prefix + normalized == target)
            {
                if (match != null)
                {
                    return null;
                }

                match = name;
            }
        }

        return match;
    }

    /// <summary>
    /// Returns the available names closest to <paramref name="requested"/>, best first: one name when there is a
    /// single best match, several when they tie (for example "log query" matching both "workspace log query" and
    /// "resource log query"), and none when nothing is close. Words are compared individually, so stale verbs
    /// ("list" for "get"), abbreviations ("filesystem" for "fs"), partial words ("task" for "scheduledtasks"),
    /// and small typos still match, but a request must share at least one non-verb word with a suggestion.
    /// </summary>
    public static IReadOnlyList<string> FindClosest(string namespaceName, string requested, IEnumerable<string> availableNames, int maxSuggestions = 3)
    {
        var namespaceTokens = Tokenize(namespaceName);
        var requestTokens = StripPrefix(Tokenize(requested), namespaceTokens);
        if (requestTokens.Length == 0)
        {
            return [];
        }

        var scored = availableNames
            .Distinct(StringComparer.Ordinal)
            .Select(name => (Name: name, Score: Score(requestTokens, StripPrefix(Tokenize(name), namespaceTokens))))
            .Where(s => s.Score >= MinimumSuggestionScore)
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
        if (scored.Count == 0)
        {
            return [];
        }

        var best = scored[0].Score;
        return [.. scored.TakeWhile(s => s.Score >= best - TieTolerance).Take(maxSuggestions).Select(s => s.Name)];
    }

    private static string Normalize(string name) => string.Join('_', Tokenize(name));

    private static string[] Tokenize(string name) =>
        name.ToLowerInvariant().Split(s_separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] StripPrefix(string[] tokens, string[] prefix) =>
        prefix.Length > 0 && tokens.Length > prefix.Length && tokens.AsSpan(0, prefix.Length).SequenceEqual(prefix)
            ? tokens[prefix.Length..]
            : tokens;

    private static double Score(string[] requestTokens, string[] candidateTokens)
    {
        if (candidateTokens.Length == 0)
        {
            return 0;
        }

        // Never suggest a command whose action differs from the requested one, such as "list" for "create".
        var requestVerbs = requestTokens.Select(VerbGroup).Where(g => g >= 0).ToHashSet();
        var candidateVerbs = candidateTokens.Select(VerbGroup).Where(g => g >= 0).ToHashSet();
        if (requestVerbs.Count > 0 && candidateVerbs.Count > 0 && !requestVerbs.Overlaps(candidateVerbs))
        {
            return 0;
        }

        var used = new bool[candidateTokens.Length];
        double total = 0;
        var sharesNonVerb = false;
        foreach (var requestToken in requestTokens)
        {
            var bestScore = 0.0;
            var bestIndex = -1;
            for (var i = 0; i < candidateTokens.Length; i++)
            {
                if (used[i])
                {
                    continue;
                }

                var score = TokenScore(requestToken, candidateTokens[i]);
                if (score > bestScore)
                {
                    (bestScore, bestIndex) = (score, i);
                }
            }

            if (bestIndex >= 0)
            {
                used[bestIndex] = true;
                total += bestScore;
                sharesNonVerb |= VerbGroup(requestToken) < 0;
            }
        }

        return sharesNonVerb ? total / Math.Max(requestTokens.Length, candidateTokens.Length) : 0;
    }

    private static double TokenScore(string a, string b)
    {
        if (a == b || Singular(a) == Singular(b))
        {
            return 1;
        }

        int groupA = VerbGroup(a), groupB = VerbGroup(b);
        if (groupA >= 0 || groupB >= 0)
        {
            return groupA == groupB ? 0.9 : 0;
        }

        var (shorter, longer) = a.Length <= b.Length ? (Singular(a), Singular(b)) : (Singular(b), Singular(a));
        if (shorter.Length >= 3 && longer.Contains(shorter, StringComparison.Ordinal))
        {
            return 0.8;
        }

        if (shorter.Length >= 2 && shorter.Length * 2 <= longer.Length && IsAbbreviation(shorter, longer))
        {
            return 0.7;
        }

        return CommandExtensions.EditDistance(a, b) <= Math.Max(1, Math.Min(a.Length, b.Length) / 3) ? 0.8 : 0;
    }

    private static string Singular(string token) => token.Length > 3 && token.EndsWith('s') ? token[..^1] : token;

    private static int VerbGroup(string token) => Array.FindIndex(s_verbGroups, group => group.Contains(token));

    // True when the letters of `abbreviation` appear in order in `word`, starting with the same letter ("fs" in "filesystem").
    private static bool IsAbbreviation(string abbreviation, string word)
    {
        if (abbreviation[0] != word[0])
        {
            return false;
        }

        var matched = 0;
        foreach (var c in word)
        {
            if (matched < abbreviation.Length && c == abbreviation[matched])
            {
                matched++;
            }
        }

        return matched == abbreviation.Length;
    }
}
