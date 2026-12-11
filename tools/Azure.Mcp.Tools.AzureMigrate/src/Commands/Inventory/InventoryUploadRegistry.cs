// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: remembers which inventory operations the upload panel has finished uploading a file for, so the wait tool can tell
/// "waiting for your file" apart from "processing it" (the Discovery Service reports Running for both). Keyed by operation ID,
/// in memory on this instance only; a missed signal only means the agent keeps the waiting line.
/// </summary>
internal static class InventoryUploadRegistry
{
    private static readonly TimeSpan s_keep = TimeSpan.FromHours(2);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> s_uploaded = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, int> s_processingWaits = new(StringComparer.OrdinalIgnoreCase);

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

    /// <summary>Returns whether the upload panel reported the operation's file as uploaded.</summary>
    internal static bool IsUploaded(string? operationId) => Key(operationId) is { } key && s_uploaded.ContainsKey(key);

    private static string? Key(string? operationId) => string.IsNullOrWhiteSpace(operationId) ? null : operationId.Trim();
}
