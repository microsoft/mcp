// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.RegularExpressions;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Redacts secrets and identifiers from transcript text before it reaches the editing agent.
/// </summary>
internal static partial class PacketSanitizer
{
    public static string? Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var result = JwtRegex().Replace(value, "<redacted-token>");
        result = BearerRegex().Replace(result, "Bearer <redacted-token>");
        result = SecretAssignmentRegex().Replace(result, m => $"{m.Groups["key"].Value}{m.Groups["sep"].Value}<redacted-secret>");
        result = GuidRegex().Replace(result, "<redacted-id>");
        result = EmailRegex().Replace(result, "<redacted-email>");
        return result;
    }

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-\._~\+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"(?<key>(?:password|secret|accountkey|sharedaccesskey|sig|token|apikey|api_key|connectionstring)[""']?)(?<sep>\s*[:=]\s*[""']?)[^\s""';,&]{6,}", RegexOptions.IgnoreCase)]
    private static partial Regex SecretAssignmentRegex();

    [GeneratedRegex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b")]
    private static partial Regex GuidRegex();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b")]
    private static partial Regex EmailRegex();
}
