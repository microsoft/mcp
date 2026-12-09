// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Metadata;

namespace Azure.Mcp.Core.Areas.Server;

[JsonSerializable(typeof(ExceptionResult))]
[JsonSerializable(typeof(MetadataDefinition))]
[JsonSerializable(typeof(ToolMetadata))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
#pragma warning disable MSMCPJSON002 // Core maintains separate contexts for different serialization contracts.
internal sealed partial class CoreJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
