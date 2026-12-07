// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

#pragma warning disable MCPJSON006 // Existing JSON contract; remove when migrated.
public sealed record DrillAddOrUpdateResourcesResult(string OperationId, [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool HasCompleted);
#pragma warning restore MCPJSON006
