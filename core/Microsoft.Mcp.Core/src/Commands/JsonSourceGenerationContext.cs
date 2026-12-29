// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Commands;

[JsonSerializable(typeof(ExceptionResult))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(List<JsonNode>))]
[JsonSerializable(typeof(List<string>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // This separate context preserves its existing null-handling contract.
internal partial class JsonSourceGenerationContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
