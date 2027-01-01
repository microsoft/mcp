// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models;

/// <summary>
/// Represents a metric definition
/// </summary>
public class MetricDefinition
{
    /// <summary>
    /// The metric name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The category of the metric
    /// </summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// The metric description
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; }

    /// <summary>
    /// The unit of measurement
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Unit { get; set; } = string.Empty;

    /// <summary>
    /// The primary aggregation type
    /// </summary>
    [JsonPropertyName("defaultAggregation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PrimaryAggregationType { get; set; }

    /// <summary>
    /// The supported aggregation types
    /// </summary>
    public List<string> SupportedAggregationTypes { get; set; } = new();

    /// <summary>
    /// Indicates if dimensions are required
    /// </summary>
    [JsonPropertyName("isDimensionRequiredWhenQuerying")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? IsDimensionRequired { get; set; }

    /// <summary>
    /// The metric namespace
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? MetricNamespace { get; set; }

    /// <summary>
    /// The allowed time intervals for this metric (e.g., "PT1M", "PT5M", "PT1H", "P1D")
    /// </summary>
    public string[] AllowedIntervals { get; set; } = [];

    /// <summary>
    /// The available dimensions for this metric
    /// </summary>
    public List<string> Dimensions { get; set; } = new();
}
