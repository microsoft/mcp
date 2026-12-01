// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Redis.Models.ManagedRedis;

namespace Azure.Mcp.Tools.Redis.Services;

// Deployment parameters retain their wire contract independently of command results.
[JsonSerializable(typeof(RedisCreateParameters))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class RedisRequestJsonContext : JsonSerializerContext;
