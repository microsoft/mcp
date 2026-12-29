// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.Core.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(FabricSensitivityLabelSettings))]
#pragma warning disable MSMCPJSON002 // Strict item-create input parsing rejects unknown, duplicate, or missing members unlike CoreJsonContext.
internal partial class FabricItemCreateInputJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
