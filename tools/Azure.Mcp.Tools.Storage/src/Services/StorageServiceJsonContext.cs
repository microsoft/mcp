// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Services.Models;

namespace Azure.Mcp.Tools.Storage.Services;

[JsonSerializable(typeof(DiskAnalysisRequest))]
[JsonSerializable(typeof(StorageAccountData))]
[JsonSerializable(typeof(StorageAccountCreateOrUpdateContent))]
[JsonSerializable(typeof(IDictionary<string, object>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class StorageServiceJsonContext : JsonSerializerContext
{
}
