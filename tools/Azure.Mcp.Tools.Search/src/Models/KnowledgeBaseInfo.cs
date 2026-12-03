// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Search.Models;

public sealed record KnowledgeBaseInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Description,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string> KnowledgeSources);
