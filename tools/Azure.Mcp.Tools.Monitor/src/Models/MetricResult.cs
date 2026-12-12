// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models;

/// <summary>
/// Represents a compact metric result optimized for minimal JSON payload
/// </summary>
public class MetricResult
{
    /// <summary>
    /// The metric name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The unit of measurement
    /// </summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>
    /// The compact time series data for this metric
    /// </summary>
    public List<MetricTimeSeries> TimeSeries { get; set; } = new();
}
