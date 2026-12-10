// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Models.Metadata;

public sealed class MetadataDefinition
{
    /// <summary>
    /// Gets or sets the boolean value of the metadata property.
    /// </summary>
    public bool Value { get; init; }

    /// <summary>
    /// Gets or sets the description of what the metadata means.
    /// </summary>
    public string Description { get; init; } = string.Empty;
}
