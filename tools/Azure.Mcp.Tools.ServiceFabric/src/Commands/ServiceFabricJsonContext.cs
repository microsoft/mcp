// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ServiceFabric.Commands.ManagedCluster;

namespace Azure.Mcp.Tools.ServiceFabric.Commands;

[JsonSerializable(typeof(ManagedClusterNodeGetCommand.ManagedClusterNodeGetCommandResult))]
[JsonSerializable(typeof(ManagedClusterNodeTypeRestartCommand.ManagedClusterNodeTypeRestartCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class ServiceFabricJsonContext : JsonSerializerContext;
