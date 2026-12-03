// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Ingestion;

/// <summary>
/// The outcome of uploading log data through the Azure Monitor Logs Ingestion API.
/// </summary>
/// <param name="Status">The ingestion operation status.</param>
/// <param name="DataCollectionRule">The data collection rule immutable ID used.</param>
/// <param name="Stream">The stream the records were sent to.</param>
/// <param name="RecordCount">The number of records uploaded.</param>
public sealed record IngestionUploadResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string DataCollectionRule,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Stream,
    int RecordCount);
