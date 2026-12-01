// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ServiceFabric.Models;

namespace Azure.Mcp.Tools.ServiceFabric.Services;

[JsonSerializable(typeof(ManagedClusterNode))]
[JsonSerializable(typeof(ListNodesResponse))]
[JsonSerializable(typeof(RestartNodeRequest))]
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class ServiceFabricApiJsonContext : JsonSerializerContext;
