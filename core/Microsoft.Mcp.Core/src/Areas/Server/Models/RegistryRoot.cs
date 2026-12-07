// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Areas.Server.Models;

#pragma warning disable MSMCPJSON005 // Explicit names preserve the public JSON contract with caller-supplied options.
/// <summary>
/// Represents the root structure of the MCP server registry JSON file.
/// Contains a collection of server configurations keyed by server name.
/// </summary>
public sealed class RegistryRoot : IRegistryRoot
{
    /// <summary>
    /// Gets the dictionary of server configurations, keyed by server name.
    /// </summary>
    [JsonPropertyName("servers")]
    public Dictionary<string, RegistryServerInfo>? Servers { get; init; }
}
#pragma warning restore MSMCPJSON005
