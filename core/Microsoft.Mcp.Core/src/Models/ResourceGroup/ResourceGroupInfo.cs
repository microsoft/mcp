// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Models.ResourceGroup;

public class ResourceGroupInfo(string name, string id, string location)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Name { get; set; } = name;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Id { get; set; } = id;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Location { get; set; } = location;
}
