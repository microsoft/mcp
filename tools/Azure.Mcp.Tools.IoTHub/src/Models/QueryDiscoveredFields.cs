// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.IoTHub.Models;

public class QueryDiscoveredFields
{
    public List<QueryDiscoveredField> Device { get; set; } = [];

    public List<QueryDiscoveredField> Tags { get; set; } = [];

    public List<QueryDiscoveredField> Desired { get; set; } = [];

    public List<QueryDiscoveredField> Reported { get; set; } = [];
}
