// Copyright (c) Microsoft Corporation.Expand commentComment on line R1Resolved
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AppService.Commands;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Models;

/// <summary>
/// Represents diagnoses results after running a Web App detector.
/// </summary>
public sealed record DiagnosisResults(
    [property: JsonPropertyName("datasets"), JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonConverter(typeof(DiagnosticDatasetListJsonConverter))] IList<DiagnosticDataset> Datasets,
    [property: JsonPropertyName("detector"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] DetectorDetails Detector);
