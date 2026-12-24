// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Storage.Commands.Account;
using Azure.Mcp.Tools.Storage.Commands.Blob;
using Azure.Mcp.Tools.Storage.Commands.Blob.Container;
using Azure.Mcp.Tools.Storage.Commands.Disk;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Services.Models;
using Azure.Mcp.Tools.Storage.Table.Commands;

namespace Azure.Mcp.Tools.Storage.Commands;

[JsonSerializable(typeof(AccountCreateCommand.AccountCreateCommandResult))]
[JsonSerializable(typeof(AccountGetCommand.AccountGetCommandResult))]
[JsonSerializable(typeof(BlobGetCommand.BlobGetCommandResult))]
[JsonSerializable(typeof(BlobInfo))]
[JsonSerializable(typeof(BlobUploadResult))]
[JsonSerializable(typeof(ContainerCreateCommand.ContainerCreateCommandResult))]
[JsonSerializable(typeof(ContainerGetCommand.ContainerGetCommandResult))]
[JsonSerializable(typeof(ContainerInfo))]
[JsonSerializable(typeof(DiskAnalysisRequest))]
[JsonSerializable(typeof(DiskDiagnoseCommand.DiskDiagnoseCommandResult))]
[JsonSerializable(typeof(IDictionary<string, object>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(StorageAccountCreateOrUpdateContent))]
[JsonSerializable(typeof(StorageAccountData))]
[JsonSerializable(typeof(StorageAccountInfo))]
[JsonSerializable(typeof(StorageAccountNetworkRuleSet))]
[JsonSerializable(typeof(StorageAccountResult))]
[JsonSerializable(typeof(TableEntityQueryCommand.TableEntityQueryCommandResult))]
[JsonSerializable(typeof(TableEntityQueryResult))]
[JsonSerializable(typeof(TableListCommand.TableListCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class StorageJsonContext : JsonSerializerContext
{
}
