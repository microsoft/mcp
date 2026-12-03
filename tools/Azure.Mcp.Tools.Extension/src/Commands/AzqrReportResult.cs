// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Extension.Commands;

// This file should only contain a single definition of AzqrReportResult
// Null-valued properties are written to preserve the result contract.
public sealed record AzqrReportResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string XlsxReportPath,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string JsonReportPath,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Stdout);
