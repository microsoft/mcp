// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: in-memory state for the card-first upload panel, on this instance only. It remembers which operations the panel finished
/// uploading a file for, so the wait tool can tell "waiting for your file" apart from "processing it" (the Discovery Service
/// reports Running for both); which operation the panel started for each session, since the agent tracks by session only; and the
/// agent's 'message' until the panel starts the upload.
/// </summary>
internal static class InventoryUploadRegistry
{
    private static readonly TimeSpan s_keep = TimeSpan.FromHours(2);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> s_uploaded = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, int> s_processingWaits = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> s_sessionOperations = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> s_pendingMessages = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> s_uploadWaits = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Records that the file of the operation was uploaded.</summary>
    internal static void MarkUploaded(string? operationId)
    {
        if (Key(operationId) is not { } key)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (KeyValuePair<string, DateTimeOffset> entry in s_uploaded)
        {
            if (now - entry.Value > s_keep)
            {
                s_uploaded.TryRemove(entry.Key, out _);
                s_processingWaits.TryRemove(entry.Key, out _);
            }
        }

        s_uploaded[key] = now;
    }

    /// <summary>
    /// Counts the wait calls that returned the operation still processing after its upload, and returns this call's number
    /// (1 for the first), so each one can give the user a different progress line.
    /// </summary>
    internal static int NextProcessingWait(string? operationId) =>
        Key(operationId) is { } key ? s_processingWaits.AddOrUpdate(key, 1, (_, count) => count + 1) : 1;

    /// <summary>Records the 'message' the agent gave when it showed the upload panel, so the panel's later start uses it.</summary>
    internal static void SetPendingMessage(string sessionId, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            s_pendingMessages.TryRemove(sessionId, out _);
        }
        else
        {
            s_pendingMessages[sessionId] = message;
        }
    }

    /// <summary>Returns the 'message' recorded when the upload panel was shown for the session, if any.</summary>
    internal static string? PendingMessage(string sessionId) => s_pendingMessages.TryGetValue(sessionId, out string? message) ? message : null;

    /// <summary>Records the operation the upload panel started for the session (or forgets it when null), since the agent never sees its operationId.</summary>
    internal static void SetSessionOperation(string sessionId, string? operationId)
    {
        if (Key(operationId) is { } key)
        {
            s_sessionOperations[sessionId] = key;
        }
        else
        {
            s_sessionOperations.TryRemove(sessionId, out _);
        }
    }

    /// <summary>Returns the latest operation the upload panel started for the session, if any.</summary>
    internal static string? SessionOperation(string? sessionId) =>
        !string.IsNullOrWhiteSpace(sessionId) && s_sessionOperations.TryGetValue(sessionId.Trim(), out string? operationId) ? operationId : null;

    /// <summary>Records when the agent first started waiting for the panel's upload in the session, if not already.</summary>
    internal static void StartUploadWait(string? sessionId)
    {
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            s_uploadWaits.TryAdd(sessionId.Trim(), DateTimeOffset.UtcNow);
        }
    }

    /// <summary>
    /// Returns whether the agent has waited longer than <paramref name="limit"/> for the panel's upload in the session; if so,
    /// forgets the wait, so a later wait (after the user says the file is uploaded) starts a new window.
    /// </summary>
    internal static bool UploadWaitExpired(string? sessionId, TimeSpan limit)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !s_uploadWaits.TryGetValue(sessionId.Trim(), out DateTimeOffset started)
            || DateTimeOffset.UtcNow - started <= limit)
        {
            return false;
        }

        ClearUploadWait(sessionId);
        return true;
    }

    /// <summary>Forgets the agent's wait for the panel's upload in the session.</summary>
    internal static void ClearUploadWait(string? sessionId)
    {
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            s_uploadWaits.TryRemove(sessionId.Trim(), out _);
        }
    }

    /// <summary>Returns whether the upload panel reported the operation's file as uploaded.</summary>
    internal static bool IsUploaded(string? operationId) => Key(operationId) is { } key && s_uploaded.ContainsKey(key);

    private static string? Key(string? operationId) => string.IsNullOrWhiteSpace(operationId) ? null : operationId.Trim();
}
