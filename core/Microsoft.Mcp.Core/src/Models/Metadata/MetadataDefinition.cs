// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Models.Metadata;

#pragma warning disable MSMCPJSON005 // Explicit names preserve the public JSON contract with caller-supplied options.
public sealed class MetadataDefinition
{
    /// <summary>
    /// Gets or sets the boolean value of the metadata property.
    /// </summary>
    [JsonPropertyName("value")]
    public bool Value { get; init; }

    /// <summary>
    /// Gets or sets the description of what the metadata means.
    /// </summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;
}
#pragma warning restore MSMCPJSON005
