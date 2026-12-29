// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Areas.Server.Options;

namespace Microsoft.Mcp.Core.Services.Telemetry;

/// <summary>
/// Validates session IDs for telemetry and reads launch context for stdio servers.
/// </summary>
internal static class ClientSessionIdTelemetry
{
    /// <summary>
    /// Accepts session IDs of at most 512 UTF-16 code units that are not empty, are not entirely
    /// whitespace, and contain no control characters.
    /// </summary>
    /// <param name="value">The opaque session ID to validate.</param>
    /// <returns>The original value if valid; otherwise, <see langword="null"/>.</returns>
    internal static string? Validate(string? value)
    {
        if (value is null || value.Length is 0 or > 512 || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        foreach (var character in value)
        {
            if (char.IsControl(character))
            {
                return null;
            }
        }

        return value;
    }

    /// <summary>
    /// Reads the Copilot and Claude Code launch IDs from the process environment only once stdio is configured.
    /// </summary>
    /// <param name="configuredTransport">The configured MCP server transport, or <see langword="null"/> before it is configured.</param>
    /// <returns>The validated launch IDs, with a <see langword="null"/> value for each unavailable or invalid ID.</returns>
    internal static (string? CopilotSessionId, string? ClaudeCodeSessionId) ReadLaunchSessionIds(string? configuredTransport)
    {
        if (configuredTransport != TransportTypes.StdIo)
        {
            return default;
        }

        return (
            Validate(Environment.GetEnvironmentVariable("COPILOT_AGENT_SESSION_ID")),
            Validate(Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID")));
    }
}
