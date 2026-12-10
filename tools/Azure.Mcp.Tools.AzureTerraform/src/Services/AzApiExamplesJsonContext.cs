// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureTerraform.Models;

namespace Azure.Mcp.Tools.AzureTerraform.Services;

[JsonSerializable(typeof(List<TerraformSampleEntry>))]
[JsonSerializable(typeof(RemarksJson))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
#pragma warning disable MSMCPJSON002 // Keep external remarks input metadata separate from tool response contracts.
internal sealed partial class AzApiExamplesJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
