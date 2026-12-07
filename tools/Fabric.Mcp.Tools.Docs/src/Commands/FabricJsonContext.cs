// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.Docs.Commands.BestPractices;
using Fabric.Mcp.Tools.Docs.Commands.PublicApis;
using Fabric.Mcp.Tools.Docs.Models;

namespace Fabric.Mcp.Tools.Docs.Commands;


[JsonSerializable(typeof(GetExamplesCommand.ExampleFileResult))]
[JsonSerializable(typeof(FabricPublicApi))]
[JsonSerializable(typeof(GetBestPracticesCommand.GetBestPracticesCommandResult))]
[JsonSerializable(typeof(GetItemApisCommand.GetItemApisCommandResult))]
[JsonSerializable(typeof(GetItemDefinitionCommand.GetItemDefinitionCommandResult))]
[JsonSerializable(typeof(GetPlatformApisCommand.GetPlatformApisCommandResult))]
[JsonSerializable(typeof(ListItemTypesCommand.ItemTypeListCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
public partial class FabricJsonContext : JsonSerializerContext
{
}
