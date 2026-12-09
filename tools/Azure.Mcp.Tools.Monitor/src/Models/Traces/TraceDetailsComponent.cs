// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceDetailsComponent(
    [property: JsonPropertyName("SubscriptionId")] string SubscriptionId,
    [property: JsonPropertyName("ResourceGroup")] string ResourceGroup,
    [property: JsonPropertyName("Name")] string Name,
    [property: JsonPropertyName("ResourceId")] string ResourceId,
    [property: JsonPropertyName("ResourceType")] string ResourceType,
    [property: JsonPropertyName("IsAzureFirst")] bool IsAzureFirst);
