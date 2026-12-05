// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

/// <summary>
/// A simplified, AOT-safe representation of a knowledge index schema.
/// </summary>
public sealed class KnowledgeIndexSchema
{
    public string? Type { get; set; }

    public string? Id { get; set; }

    public string? Name { get; set; }

    public string? Version { get; set; }

    public string? Description { get; set; }

    public Dictionary<string, string?>? Tags { get; set; }
}
