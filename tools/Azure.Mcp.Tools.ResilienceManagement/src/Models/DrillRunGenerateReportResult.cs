// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record DrillRunGenerateReportResult(
    string OperationId,
#pragma warning disable MCPJSON006 // Existing JSON contract; remove when migrated.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool HasCompleted,
#pragma warning restore MCPJSON006
    DrillRunReportInfo? Report);
