// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Areas.Tools.Commands;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Microsoft.Mcp.Core.Models;

[JsonSerializable(typeof(CommandResponse))]
[JsonSerializable(typeof(Dictionary<string, bool>))]
[JsonSerializable(typeof(ETag), TypeInfoPropertyName = "McpETag")]
[JsonSerializable(typeof(List<CommandInfo>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(NormalizedError))]
[JsonSerializable(typeof(ToolMetadata))]
[JsonSerializable(typeof(ToolsListCommand.ToolsListResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // This public context preserves its existing null-handling contract.
public sealed partial class ModelsJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
