// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

#pragma warning disable MSMCPJSON006 // Existing JSON contract; remove when migrated.
public sealed record DrillValidateForExecutionResult(string OperationId, [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool HasCompleted);
#pragma warning restore MSMCPJSON006
