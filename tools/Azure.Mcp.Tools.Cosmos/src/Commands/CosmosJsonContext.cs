// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Cosmos.Commands.Container;
using Azure.Mcp.Tools.Cosmos.Commands.Item;

namespace Azure.Mcp.Tools.Cosmos.Commands;

[JsonSerializable(typeof(ContainerSchemaInferCommand.ContainerSchemaInferCommandResult))]
[JsonSerializable(typeof(CosmosListCommand.CosmosListCommandResult))]
[JsonSerializable(typeof(ItemGetCommand.ItemGetCommandResult))]
[JsonSerializable(typeof(ItemListRecentCommand.ItemListRecentCommandResult))]
[JsonSerializable(typeof(ItemQueryCommand.ItemQueryCommandResult))]
[JsonSerializable(typeof(ItemTextSearchCommand.ItemTextSearchCommandResult))]
[JsonSerializable(typeof(ItemVectorSearchCommand.ItemVectorSearchCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class CosmosJsonContext : JsonSerializerContext
{
}
