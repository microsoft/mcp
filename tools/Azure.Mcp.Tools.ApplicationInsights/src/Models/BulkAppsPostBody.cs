// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ApplicationInsights.Models;

/// <summary>
/// A contract between the profiler dataplane and the client to post for BulkApps.
/// </summary>
public class BulkAppsPostBody
{
    /// <summary>
    /// List of apps.
    /// </summary>
    // Preserve the Profiler request contract independently of MCP result null omission.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IEnumerable<Guid> Apps { get; init; } = default!;
}
