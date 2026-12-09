// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands;

[JsonSerializable(typeof(IgnoreConditionSample))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class DefaultIgnoreJsonContext : JsonSerializerContext;
