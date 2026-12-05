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
internal partial class MinimalJsonContext : JsonSerializerContext;
