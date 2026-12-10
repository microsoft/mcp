// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Redis.Models.ManagedRedis;

namespace Azure.Mcp.Tools.Redis.Commands;

[JsonSerializable(typeof(RedisCreateParameters))]
[JsonSerializable(typeof(ResourceCreateCommand.ResourceCreateCommandResult))]
[JsonSerializable(typeof(ResourceListCommand.ResourceListCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class RedisJsonContext : JsonSerializerContext;
