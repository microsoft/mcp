// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models;

public class WorkspaceInfo
{
    public required string Name { get; set; }
    public required string CustomerId { get; set; }

    [JsonIgnore]
    public string? ResourceId { get; set; }
}
