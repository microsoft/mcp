// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Core.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(FabricSensitivityLabelSettings))]
#pragma warning disable MCPJSON001, MCPJSON002 // Existing JSON contract; remove when migrated.
internal partial class FabricItemCreateInputJsonContext : JsonSerializerContext;
#pragma warning restore MCPJSON001, MCPJSON002
