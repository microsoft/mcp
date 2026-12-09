// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: hands an assessment the settings card started to the agent's wait tool, which waits for it right after the card is shown.
/// Keyed by the inventory session, in memory on this instance only, and holds only the create result (IDs, no SAS URL).
/// </summary>
internal static class AssessmentStartRegistry
{
    private static readonly ConcurrentDictionary<string, AssessmentCommandResult> s_started = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> s_waitingSince = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Forgets any earlier start of the session, when the settings card is shown again.</summary>
    internal static void Reset(string? sessionId)
    {
        if (Key(sessionId) is { } key)
        {
            s_started.TryRemove(key, out _);
            s_waitingSince.TryRemove(key, out _);
        }
    }

    /// <summary>Records a create result for the session: started, failed or waiting for the user to confirm inventory issues.</summary>
    internal static void Record(string? sessionId, AssessmentCommandResult result)
    {
        if (Key(sessionId) is { } key)
        {
            s_started[key] = result;
        }
    }

    /// <summary>Takes the recorded create result of the session, if any.</summary>
    internal static bool TryTake(string? sessionId, out AssessmentCommandResult? result)
    {
        result = null;
        if (Key(sessionId) is not { } key || !s_started.TryRemove(key, out result))
        {
            return false;
        }

        s_waitingSince.TryRemove(key, out _);
        return true;
    }

    /// <summary>Returns how long the agent has been waiting for the session's card, starting the clock on the first call.</summary>
    internal static TimeSpan WaitingFor(string sessionId) => DateTimeOffset.UtcNow - s_waitingSince.GetOrAdd(Key(sessionId)!, _ => DateTimeOffset.UtcNow);

    private static string? Key(string? sessionId) => string.IsNullOrWhiteSpace(sessionId) ? null : sessionId.Trim();
}
