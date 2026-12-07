// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Commands;

namespace Microsoft.Mcp.Core.Areas.Server.Models;

#pragma warning disable MSMCPJSON005 // Explicit names preserve the public JSON contract with caller-supplied options.
/// <summary>
/// Represents a composite tool definition that groups multiple related operations together.
/// Used to create consolidated tools from the *_mcp_consolidated_tools JSON configuration.
/// </summary>
public sealed class ConsolidatedToolDefinition
{
    /// <summary>
    /// Gets or sets the name of the composite tool.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets or sets the description of the composite tool's capabilities and purpose.
    /// </summary>
    [JsonPropertyName("description")]
    public required string Description { get; init; }

    /// <summary>
    /// Gets or sets the tool metadata containing capability information.
    /// </summary>
    [JsonPropertyName("toolMetadata")]
    public required ToolMetadata ToolMetadata { get; init; }

    /// <summary>
    /// Gets or sets the list of tool names that are mapped to this consolidated tool.
    /// </summary>
    [JsonPropertyName("mappedToolList")]
    public required HashSet<string> MappedToolList { get; init; }
}
#pragma warning restore MSMCPJSON005
