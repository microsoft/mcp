// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Core.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false,
    MaxDepth = 8)]
[JsonSerializable(typeof(FabricItemDefinition))]
[JsonSerializable(typeof(FabricItemDefinitionFile[]))]
#pragma warning disable MSMCPJSON002 // Strict, depth-limited definition input parsing differs from CoreJsonContext.
internal partial class FabricItemDefinitionInputJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
