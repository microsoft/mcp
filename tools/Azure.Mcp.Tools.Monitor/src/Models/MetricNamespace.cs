// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models;

/// <summary>
/// Represents a metric namespace
/// </summary>
public class MetricNamespace
{
    /// <summary>
    /// The namespace name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The namespace type
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// The classification type of the namespace
    /// </summary>
    public string ClassificationType { get; set; } = string.Empty;
}
