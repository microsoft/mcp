// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.RegularExpressions;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Checks a candidate's changed files against the experiment's <c>editablePaths</c> and <c>frozenPaths</c>,
/// and selects the regression tier from the blast radius of the change.
/// </summary>
internal static class PathPolicy
{
    public const string ScopedTier = "scoped";
    public const string FullTier = "full";

    public static PathCheckResult Check(IEnumerable<string> changedFiles, ExperimentDefinition experiment)
    {
        var files = changedFiles
            .Select(Normalize)
            .Where(f => f.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        var frozen = experiment.FrozenPaths.Select(ToRegex).ToList();
        var editable = experiment.EditablePaths.Select(ToRegex).ToList();

        var frozenViolations = files.Where(f => frozen.Any(r => r.IsMatch(f))).ToList();
        var outside = files.Where(f => !frozenViolations.Contains(f) && editable.Count > 0 && !editable.Any(r => r.IsMatch(f))).ToList();

        var toolsets = files
            .Where(f => f.StartsWith("tools/", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Split('/')[1])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        var tier = files.Count > 0 && files.All(f => f.StartsWith("tools/", StringComparison.OrdinalIgnoreCase)) ? ScopedTier : FullTier;

        return new PathCheckResult(files, frozenViolations, outside, tier, toolsets);
    }

    internal static string Normalize(string path) => path.Trim().Replace('\\', '/').TrimStart('.', '/');

    /// <summary>
    /// Converts a repository glob (<c>**</c> any depth, <c>*</c> within a segment, <c>?</c> one character) to a regex.
    /// </summary>
    internal static Regex ToRegex(string glob)
    {
        var pattern = Normalize(glob);
        var sb = new StringBuilder("^");
        for (var i = 0; i < pattern.Length; i++)
        {
            var ch = pattern[i];
            if (ch == '*' && i + 1 < pattern.Length && pattern[i + 1] == '*')
            {
                i++;
                if (i + 1 < pattern.Length && pattern[i + 1] == '/')
                {
                    i++;
                    sb.Append("(?:.*/)?");
                }
                else
                {
                    sb.Append(".*");
                }
            }
            else if (ch == '*')
            {
                sb.Append("[^/]*");
            }
            else if (ch == '?')
            {
                sb.Append("[^/]");
            }
            else
            {
                sb.Append(Regex.Escape(ch.ToString()));
            }
        }

        sb.Append('$');
        return new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
