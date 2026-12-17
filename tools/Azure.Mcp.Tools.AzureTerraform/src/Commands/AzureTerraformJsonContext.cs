// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureTerraform.Models;

namespace Azure.Mcp.Tools.AzureTerraform.Commands;

[JsonSerializable(typeof(AvmDocumentationResult))]
[JsonSerializable(typeof(AvmModule))]
[JsonSerializable(typeof(AvmModuleListResult))]
[JsonSerializable(typeof(AvmVersion))]
[JsonSerializable(typeof(AvmVersionListResult))]
[JsonSerializable(typeof(AzApiDocsResult))]
[JsonSerializable(typeof(AzApiExample))]
[JsonSerializable(typeof(AztfexportCommandResult))]
[JsonSerializable(typeof(AzureRMDocsResult))]
[JsonSerializable(typeof(ConftestCommandResult))]
[JsonSerializable(typeof(InstallationHelp))]
[JsonSerializable(typeof(InstallationMethod))]
[JsonSerializable(typeof(List<ArgumentDetail>))]
[JsonSerializable(typeof(List<AttributeDetail>))]
[JsonSerializable(typeof(List<AvmModule>))]
[JsonSerializable(typeof(List<AvmVersion>))]
[JsonSerializable(typeof(List<AzApiExample>))]
[JsonSerializable(typeof(List<InstallationMethod>))]
[JsonSerializable(typeof(List<string>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
#pragma warning disable MSMCPJSON002 // Keep tool response metadata separate from the external GitHub and remarks input contracts.
internal partial class AzureTerraformJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
