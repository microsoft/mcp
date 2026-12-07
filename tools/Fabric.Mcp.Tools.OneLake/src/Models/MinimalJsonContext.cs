// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.OneLake.Commands.File;

namespace Fabric.Mcp.Tools.OneLake.Models;

[JsonSerializable(typeof(BlobListCommand.BlobListCommandResult))]
[JsonSerializable(typeof(FileSystemItem))]
[JsonSerializable(typeof(List<FileSystemItem>))]
[JsonSerializable(typeof(List<OneLakeFileInfo>))]
[JsonSerializable(typeof(OneLakeFileInfo))]
[JsonSerializable(typeof(PathListCommand.PathListResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // Existing JSON contract; remove when migrated.
internal partial class MinimalJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
