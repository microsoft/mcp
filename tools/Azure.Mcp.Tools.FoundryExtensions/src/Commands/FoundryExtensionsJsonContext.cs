// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.FoundryExtensions.Models;

namespace Azure.Mcp.Tools.FoundryExtensions.Commands;

[JsonSerializable(typeof(AiResourceInformation))]
[JsonSerializable(typeof(ChatCompletionChoice))]
[JsonSerializable(typeof(ChatCompletionCreateResult))]
[JsonSerializable(typeof(ChatCompletionMessage))]
[JsonSerializable(typeof(ChatCompletionResult))]
[JsonSerializable(typeof(ChatCompletionUsageInfo))]
[JsonSerializable(typeof(CompletionResult))]
[JsonSerializable(typeof(CompletionUsageInfo))]
[JsonSerializable(typeof(DeploymentInformation))]
[JsonSerializable(typeof(EmbeddingData))]
[JsonSerializable(typeof(EmbeddingResult))]
[JsonSerializable(typeof(EmbeddingUsageInfo))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(KnowledgeIndexInformation))]
[JsonSerializable(typeof(KnowledgeIndexListCommand.KnowledgeIndexListCommandResult))]
[JsonSerializable(typeof(KnowledgeIndexSchema))]
[JsonSerializable(typeof(KnowledgeIndexSchemaCommand.KnowledgeIndexSchemaCommandResult))]
[JsonSerializable(typeof(OpenAiChatCompletionsCreateCommand.OpenAiChatCompletionsCreateCommandResult))]
[JsonSerializable(typeof(OpenAiCompletionsCreateCommand.OpenAiCompletionsCreateCommandResult))]
[JsonSerializable(typeof(OpenAiEmbeddingsCreateCommand.OpenAiEmbeddingsCreateCommandResult))]
[JsonSerializable(typeof(OpenAiModelCapabilities))]
[JsonSerializable(typeof(OpenAiModelDeployment))]
[JsonSerializable(typeof(OpenAiModelsListCommand.OpenAiModelsListCommandResult))]
[JsonSerializable(typeof(OpenAiModelsListResult))]
[JsonSerializable(typeof(ResourceGetCommand.ResourceGetCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class FoundryExtensionsJsonContext : JsonSerializerContext;
