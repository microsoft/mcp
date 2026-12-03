// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Models.Resource;

public class GenericResourceInfo(string name, string id, string type, string location)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Name { get; set; } = name;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Id { get; set; } = id;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Type { get; set; } = type;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Location { get; set; } = location;
}
