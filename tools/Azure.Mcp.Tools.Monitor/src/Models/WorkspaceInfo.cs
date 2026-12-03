// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models;

public class WorkspaceInfo
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string CustomerId { get; set; }
}
