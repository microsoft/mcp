// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Deploy.Models;

public sealed class MermaidData
{
    public string Code { get; set; } = string.Empty;

    public MermaidConfig Mermaid { get; set; } = new();
}

public sealed class MermaidConfig
{
    public string Theme { get; set; } = "default";
}
