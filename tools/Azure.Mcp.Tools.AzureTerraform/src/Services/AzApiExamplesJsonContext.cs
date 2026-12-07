// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureTerraform.Models;

namespace Azure.Mcp.Tools.AzureTerraform.Services;

[JsonSerializable(typeof(List<TerraformSampleEntry>))]
[JsonSerializable(typeof(RemarksJson))]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // Existing JSON contract; remove when migrated.
internal sealed partial class AzApiExamplesJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
