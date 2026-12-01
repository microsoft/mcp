// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AppLens.Models;

// Keep the service wire contract independent of MCP result serialization.
[JsonSerializable(typeof(ChatMessage))]
[JsonSerializable(typeof(ChatMessageRequestBody))]
[JsonSerializable(typeof(ChatMessageResponseBody))]
[JsonSerializable(typeof(JsonElement[]))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class AppLensSignalRJsonContext : JsonSerializerContext;
