// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.IoTHub.Commands.IoTHub;
using Azure.Mcp.Tools.IoTHub.Models;

namespace Azure.Mcp.Tools.IoTHub.Commands;

[JsonSerializable(typeof(DeviceIdentity))]
[JsonSerializable(typeof(DeviceListResult))]
[JsonSerializable(typeof(DeviceTwin))]
[JsonSerializable(typeof(EndpointHealthData))]
[JsonSerializable(typeof(EndpointHealthDataListResult))]
[JsonSerializable(typeof(IoTHubDescription))]
[JsonSerializable(typeof(IoTHubGetCommand.IoTHubGetCommandResult))]
[JsonSerializable(typeof(IoTHubProperties))]
[JsonSerializable(typeof(IoTHubQueryPage))]
[JsonSerializable(typeof(IoTHubQueryRequest))]
[JsonSerializable(typeof(IoTHubQueryRunResult))]
[JsonSerializable(typeof(IoTHubRegistryStatistics))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(List<DeviceIdentity>))]
[JsonSerializable(typeof(List<DeviceTwin>))]
[JsonSerializable(typeof(List<JsonElement>))]
[JsonSerializable(typeof(List<QueryDiscoveredField>))]
[JsonSerializable(typeof(List<QueryPredicate>))]
[JsonSerializable(typeof(QueryCompileRequest))]
[JsonSerializable(typeof(QueryDiscoveredField))]
[JsonSerializable(typeof(QueryDiscoveredFields))]
[JsonSerializable(typeof(QueryPredicate))]
[JsonSerializable(typeof(RoutingDiagnosticError))]
[JsonSerializable(typeof(RoutingEndpointDetails))]
[JsonSerializable(typeof(RoutingEndpointDiagnostic))]
[JsonSerializable(typeof(RoutingEndpointDiagnostics))]
[JsonSerializable(typeof(RoutingEndpointHealthResult))]
[JsonSerializable(typeof(RoutingEndpointHealthSnapshot))]
[JsonSerializable(typeof(RoutingHubEmitted))]
[JsonSerializable(typeof(RoutingMetricEvidence))]
[JsonSerializable(typeof(RoutingObservationWindow))]
[JsonSerializable(typeof(RoutingTargetEmitted))]
[JsonSerializable(typeof(RoutingTargetInfo))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(string))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class IoTHubJsonContext : JsonSerializerContext
{
}
