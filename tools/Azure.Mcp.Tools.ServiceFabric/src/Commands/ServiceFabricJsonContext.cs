// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ServiceFabric.Commands.ManagedCluster;
using Azure.Mcp.Tools.ServiceFabric.Models;

namespace Azure.Mcp.Tools.ServiceFabric.Commands;

[JsonSerializable(typeof(ListNodesResponse))]
[JsonSerializable(typeof(ManagedClusterNode))]
[JsonSerializable(typeof(ManagedClusterNodeGetCommand.ManagedClusterNodeGetCommandResult))]
[JsonSerializable(typeof(ManagedClusterNodeProperties))]
[JsonSerializable(typeof(ManagedClusterNodeTypeRestartCommand.ManagedClusterNodeTypeRestartCommandResult))]
[JsonSerializable(typeof(NodeDeactivationInfo))]
[JsonSerializable(typeof(NodeDeactivationTask))]
[JsonSerializable(typeof(NodeIdentifier))]
[JsonSerializable(typeof(PendingSafetyCheck))]
[JsonSerializable(typeof(RestartNodeRequest))]
[JsonSerializable(typeof(RestartNodeResponse))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class ServiceFabricJsonContext : JsonSerializerContext;
