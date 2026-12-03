// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Docs.Models;

public record FabricPublicApi(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string apiSpecification,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] IDictionary<string, string> apiModelDefinitions);
