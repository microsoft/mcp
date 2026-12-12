// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureMigrate.Helpers;

/// <summary>
/// Detects an inventory that completed with data-quality warnings (for example missing or invalid CPU, memory or storage) from the
/// Discovery Service operation 'result'. The operation status is 'Succeeded' either way; only the result text, written by the
/// inventory agent, says "Import completed with warnings." and lists the "Data-quality items".
/// </summary>
internal static class InventoryIssues
{
    internal const string WarningsMarker = "completed with warnings";
    internal const string ItemsMarker = "Data-quality items";

    // A text update's summary flags issues with a "Warning:" item instead (for example "**Warning:** 3 servers have no usable
    // allocated storage capacity"); "Warning" followed by "**:" covers the bold form.
    private static readonly System.Text.RegularExpressions.Regex s_warningItem =
        new(@"\bWarnings?(\*\*)?\s*:", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A refreshed inventory may count them in prose instead (for example "One remaining warning affects 3 servers").
    private static readonly System.Text.RegularExpressions.Regex s_countedWarning =
        new(@"\b(?:[1-9]\d*|one|two|three|four|five|six|seven|eight|nine|ten)\s+(?:(?:remaining|outstanding|open)\s+)?warnings?\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private const int MaxSummaryLength = 600;

    // The assessment cannot size a server whose operating system is missing or invalid, even when the import calls it "a minor
    // note" (for example "3 servers lack operating-system information; their OS remains unknown").
    private static readonly System.Text.RegularExpressions.Regex s_osIssue =
        new(@"(?<!\b0\s+)(?<!\bno\s+)\bservers?\b[^.\n]{0,40}?\b(?:lacks?|lacking|missing|without|unknown|invalid|unrecognized)\b[^.\n]{0,30}?\b(?:operating[- ]systems?|OS)\b" +
            @"|\b(?:operating[- ]systems?|OS)\b[^.\n]{0,30}?\b(?:is|are|remains?|stays?)\s+(?:unknown|missing|invalid|not\s+valid|unrecognized)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Returns true when the inventory result reports data-quality warnings, including missing or invalid operating systems.</summary>
    internal static bool HasWarnings(string? result) =>
        !string.IsNullOrWhiteSpace(result)
        && (result.Contains(WarningsMarker, StringComparison.OrdinalIgnoreCase)
            || result.Contains(ItemsMarker, StringComparison.OrdinalIgnoreCase)
            || s_warningItem.IsMatch(result)
            || s_countedWarning.IsMatch(result)
            || s_osIssue.IsMatch(result));

    /// <summary>
    /// Returns the data-quality items of the result as one line (for example "1 server has a missing or invalid CPU core count;
    /// 2 servers have missing or invalid memory sizes"), or a shortened result when it lists none.
    /// </summary>
    internal static string Summarize(string result)
    {
        int start = result.IndexOf(ItemsMarker, StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
        {
            var items = new List<string>();
            foreach (string line in result[start..].Split('\n').Skip(1).Select(l => l.Trim()))
            {
                if (line.StartsWith('-') || line.StartsWith('*'))
                {
                    items.Add(line.TrimStart('-', '*', ' ').Replace("**", string.Empty, StringComparison.Ordinal).TrimEnd('.'));
                }
                else if (line.Length > 0 && items.Count > 0)
                {
                    break;
                }
            }

            if (items.Count > 0)
            {
                return Truncate(string.Join("; ", items) + ".");
            }
        }

        return Truncate(result.Replace("**", string.Empty, StringComparison.Ordinal).Trim());
    }

    private static string Truncate(string text) => text.Length <= MaxSummaryLength ? text : text[..MaxSummaryLength] + "…";
}
