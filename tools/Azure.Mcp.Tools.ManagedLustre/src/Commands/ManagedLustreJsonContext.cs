// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.AutoexportJob;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.AutoimportJob;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.ExpansionJob;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.ImportJob;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.Sku;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.SubnetSize;
using Azure.Mcp.Tools.ManagedLustre.Models;

namespace Azure.Mcp.Tools.ManagedLustre.Commands;

[JsonSerializable(typeof(AutoexportJob))]
[JsonSerializable(typeof(AutoexportJobCancelCommand.AutoexportJobCancelResult))]
[JsonSerializable(typeof(AutoexportJobCreateCommand.AutoexportJobCreateResult))]
[JsonSerializable(typeof(AutoexportJobDeleteCommand.AutoexportJobDeleteResult))]
[JsonSerializable(typeof(AutoexportJobGetCommand.AutoexportJobGetResult))]
[JsonSerializable(typeof(AutoexportJobProperties))]
[JsonSerializable(typeof(AutoexportJobStatus))]
[JsonSerializable(typeof(AutoimportJob))]
[JsonSerializable(typeof(AutoimportJobCancelCommand.AutoimportJobCancelResult))]
[JsonSerializable(typeof(AutoimportJobCreateCommand.AutoimportJobCreateResult))]
[JsonSerializable(typeof(AutoimportJobDeleteCommand.AutoimportJobDeleteResult))]
[JsonSerializable(typeof(AutoimportJobGetCommand.AutoimportJobGetResult))]
[JsonSerializable(typeof(AutoimportJobProperties))]
[JsonSerializable(typeof(AutoimportJobStatus))]
[JsonSerializable(typeof(BlobSyncEvents))]
[JsonSerializable(typeof(ExpansionJob))]
[JsonSerializable(typeof(ExpansionJobCreateCommand.ExpansionJobCreateResult))]
[JsonSerializable(typeof(ExpansionJobDeleteCommand.ExpansionJobDeleteResult))]
[JsonSerializable(typeof(ExpansionJobGetCommand.ExpansionJobGetResult))]
[JsonSerializable(typeof(ExpansionJobProperties))]
[JsonSerializable(typeof(ExpansionJobStatus))]
[JsonSerializable(typeof(FileSystemCreateCommand.FileSystemCreateResult))]
[JsonSerializable(typeof(FileSystemListCommand.FileSystemListResult))]
[JsonSerializable(typeof(FileSystemUpdateCommand.FileSystemUpdateResult))]
[JsonSerializable(typeof(ImportJob))]
[JsonSerializable(typeof(ImportJobCancelCommand.ImportJobCancelResult))]
[JsonSerializable(typeof(ImportJobCreateCommand.ImportJobCreateResult))]
[JsonSerializable(typeof(ImportJobDeleteCommand.ImportJobDeleteResult))]
[JsonSerializable(typeof(ImportJobGetCommand.ImportJobGetResult))]
[JsonSerializable(typeof(ImportJobProperties))]
[JsonSerializable(typeof(ImportJobStatus))]
[JsonSerializable(typeof(LustreFileSystem))]
[JsonSerializable(typeof(ManagedLustreSkuCapability))]
[JsonSerializable(typeof(ManagedLustreSkuInfo))]
[JsonSerializable(typeof(SkuGetCommand.SkuGetResult))]
[JsonSerializable(typeof(SubnetSizeAskCommand.FileSystemSubnetSizeResult))]
[JsonSerializable(typeof(SubnetSizeValidateCommand.FileSystemCheckSubnetResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class ManagedLustreJsonContext : JsonSerializerContext;
