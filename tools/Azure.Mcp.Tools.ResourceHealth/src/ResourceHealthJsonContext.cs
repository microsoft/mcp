// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ResourceHealth.Commands.AvailabilityStatus;
using Azure.Mcp.Tools.ResourceHealth.Commands.ServiceHealthEvents;
using Azure.Mcp.Tools.ResourceHealth.Models;
using Azure.Mcp.Tools.ResourceHealth.Models.Internal;

namespace Azure.Mcp.Tools.ResourceHealth;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(AvailabilityStatus))]
[JsonSerializable(typeof(AvailabilityStatusGetCommand.AvailabilityStatusGetCommandResult))]
[JsonSerializable(typeof(AvailabilityStatusListResponse))]
[JsonSerializable(typeof(AvailabilityStatusResponse))]
[JsonSerializable(typeof(List<AvailabilityStatus>))]
[JsonSerializable(typeof(List<ServiceHealthEvent>))]
[JsonSerializable(typeof(ServiceHealthEvent))]
[JsonSerializable(typeof(ServiceHealthEventListResponse))]
[JsonSerializable(typeof(ServiceHealthEventResponse))]
[JsonSerializable(typeof(ServiceHealthEventsListCommand.ServiceHealthEventsListCommandResult))]
internal partial class ResourceHealthJsonContext : JsonSerializerContext;
