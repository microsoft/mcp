// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceMetricsQuery(
    [property: JsonPropertyName("var-sub")] string Subscription,
    [property: JsonPropertyName("var-rg")] string ResourceGroup,
    [property: JsonPropertyName("var-ns")] string Namespace,
    [property: JsonPropertyName("var-res")] string Resource,
    string From,
    string To,
    [property: JsonPropertyName("var-service")] string Service,
    [property: JsonPropertyName("var-operation")] string Operation,
    [property: JsonPropertyName("var-status")] string Status);
