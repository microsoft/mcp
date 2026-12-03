// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Redis.Commands;

namespace Azure.Mcp.Tools.Redis.Tests;

[JsonSerializable(typeof(ResourceCreateCommand.ResourceCreateCommandResult))]
[JsonSerializable(typeof(ResourceListCommand.ResourceListCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class RedisLegacyJsonContext : JsonSerializerContext;
