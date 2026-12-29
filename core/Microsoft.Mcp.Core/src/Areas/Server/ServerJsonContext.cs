// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Metadata;
using ModelContextProtocol.Protocol;

namespace Microsoft.Mcp.Core.Areas.Server;

[JsonSerializable(typeof(CallToolResult))]
[JsonSerializable(typeof(ConsolidatedToolDefinition))]
[JsonSerializable(typeof(ContinuationBinding))]
[JsonSerializable(typeof(Dictionary<string, RegistryServerInfo>))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
[JsonSerializable(typeof(IEnumerable<Tool>))]
[JsonSerializable(typeof(IEnumerable<ToolCommandInfo>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(List<ConsolidatedToolDefinition>))]
[JsonSerializable(typeof(MetadataDefinition))]
[JsonSerializable(typeof(ProtectedContinuationPayload))]
[JsonSerializable(typeof(RegistryRoot))]
[JsonSerializable(typeof(RegistryServerInfo))]
[JsonSerializable(typeof(Tool))]
[JsonSerializable(typeof(ToolCommandInfo))]
[JsonSerializable(typeof(ToolMetadata))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
#pragma warning disable MSMCPJSON002 // Core maintains separate contexts for different serialization contracts.
internal sealed partial class ServerJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
