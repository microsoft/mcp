// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Redis.Commands;

[JsonSerializable(typeof(ResourceListCommand.ResourceListCommandResult))]
[JsonSerializable(typeof(ResourceCreateCommand.ResourceCreateCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class RedisJsonContext : JsonSerializerContext;
