// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Areas.Server.Options;

/// <summary>
/// Configuration for the remote HTTP MCP endpoint and its OAuth protected resource.
/// </summary>
public sealed class McpHttpEndpointOptions
{
    /// <summary>
    /// The configuration section containing the remote HTTP endpoint settings.
    /// </summary>
    public const string SectionName = "McpServer";

    /// <summary>
    /// Gets or sets the canonical public resource URI. Its path also determines the MCP endpoint path.
    /// </summary>
    public string? Resource { get; set; }

    /// <summary>
    /// Gets or sets authorization server issuer identifiers.
    /// </summary>
    public string[] AuthorizationServers { get; set; } = [];
}
