// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureMigrate.Models;

namespace Azure.Mcp.Tools.AzureMigrate.Helpers;

[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(MigrateProjectCreateContent))]
[JsonSerializable(typeof(MigrateProjectProperties))]
[JsonSerializable(typeof(MigrateProjectResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
#pragma warning disable MSMCPJSON002 // Keep Migrate project ARM contracts separate from command and landing-zone contracts.
internal partial class AzureMigrateSerializerContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
