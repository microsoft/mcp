// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.FoundryExtensions.Commands;
using Azure.Mcp.Tools.FoundryExtensions.Models;
using Xunit;

namespace Azure.Mcp.Tools.FoundryExtensions.Tests;

public sealed class FoundryExtensionsJsonContextTests()
{
    [Theory]
    [InlineData(0, null)]
    [InlineData(2, "")]
    public void ChatCompletion_IncludesDefaultValues(int value, string? fingerprint)
    {
        var result = new OpenAiChatCompletionsCreateCommand.OpenAiChatCompletionsCreateCommandResult(
            new("chat-id", "chat.completion", value, "model",
                [new(value, new("assistant", "", null, null, null), "stop", null)],
                new(value, value, value), fingerprint),
            "resource", "deployment");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiChatCompletionsCreateCommandResult);

        Assert.Equal(["result", "resourceName", "deploymentName"], output.EnumerateObject().Select(property => property.Name));
        var completion = output.GetProperty("result");
        Assert.Equal(value, completion.GetProperty("created").GetInt64());
        var choice = completion.GetProperty("choices")[0];
        Assert.Equal(value, choice.GetProperty("index").GetInt32());
        Assert.Equal("stop", choice.GetProperty("finish_reason").GetString());
        Assert.False(choice.TryGetProperty("logprobs", out _));
        var message = choice.GetProperty("message");
        Assert.Equal(["role", "content"], message.EnumerateObject().Select(property => property.Name));
        Assert.Equal("", message.GetProperty("content").GetString());
        var usage = completion.GetProperty("usage");
        Assert.Equal(value, usage.GetProperty("prompt_tokens").GetInt32());
        Assert.Equal(value, usage.GetProperty("completion_tokens").GetInt32());
        Assert.Equal(value, usage.GetProperty("total_tokens").GetInt32());
        Assert.Equal(fingerprint is not null, completion.TryGetProperty("system_fingerprint", out var fingerprintValue));
        if (fingerprint is not null)
        {
            Assert.Equal(fingerprint, fingerprintValue.GetString());
        }
    }

    [Fact]
    public void ChatCompletion_PreservesDefaultsInsideJsonElements()
    {
        using var document = JsonDocument.Parse("""{"count":0,"enabled":false,"empty":"","missing":null}""");
        var extra = document.RootElement.Clone();
        var result = new ChatCompletionResult("", "", 0, "",
            [new(0, new("", "", null, extra, extra), null, extra)],
            new(0, 0, 0), null);

        var output = JsonSerializer.SerializeToElement(result, FoundryExtensionsJsonContext.Default.ChatCompletionResult);
        var choice = output.GetProperty("choices")[0];
        var functionCall = choice.GetProperty("message").GetProperty("function_call");
        Assert.Equal(0, functionCall.GetProperty("count").GetInt32());
        Assert.False(functionCall.GetProperty("enabled").GetBoolean());
        Assert.Equal("", functionCall.GetProperty("empty").GetString());
        Assert.Equal(JsonValueKind.Null, functionCall.GetProperty("missing").ValueKind);
        Assert.Equal(extra.GetRawText(), choice.GetProperty("logprobs").GetRawText());
        Assert.Equal(extra.GetRawText(), choice.GetProperty("message").GetProperty("tool_calls").GetRawText());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Embedding_IncludesDefaultValues(int value)
    {
        var result = new OpenAiEmbeddingsCreateCommand.OpenAiEmbeddingsCreateCommandResult(
            new("list", [new("embedding", value, [0f])], "model", new(value, value)),
            "resource", "deployment", "");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiEmbeddingsCreateCommandResult);

        var embedding = output.GetProperty("embeddingResult");
        Assert.Equal(value, embedding.GetProperty("data")[0].GetProperty("index").GetInt32());
        Assert.Equal(0f, embedding.GetProperty("data")[0].GetProperty("embedding")[0].GetSingle());
        Assert.Equal(value, embedding.GetProperty("usage").GetProperty("prompt_tokens").GetInt32());
        Assert.Equal(value, embedding.GetProperty("usage").GetProperty("total_tokens").GetInt32());
        Assert.Equal("", output.GetProperty("inputText").GetString());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void ModelsList_IncludesFalseCapabilities(int? capacity, bool enabled)
    {
        var result = new OpenAiModelsListCommand.OpenAiModelsListCommandResult(
            new([new("deployment", "model", "", null, capacity, null, capacity.HasValue ? DateTime.MinValue : null, null,
                new(enabled, enabled, enabled, enabled))], "resource"), "resource");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiModelsListCommandResult);

        var model = output.GetProperty("modelsListResult").GetProperty("models")[0];
        Assert.Equal("", model.GetProperty("modelVersion").GetString());
        Assert.False(model.TryGetProperty("scaleType", out _));
        Assert.Equal(capacity.HasValue, model.TryGetProperty("createdAt", out var createdAt));
        if (capacity.HasValue)
        {
            Assert.Equal(DateTime.MinValue, createdAt.GetDateTime());
        }
        Assert.Equal(capacity.HasValue, model.TryGetProperty("capacity", out var value));
        if (capacity.HasValue)
        {
            Assert.Equal(capacity.Value, value.GetInt32());
        }
        var capabilities = model.GetProperty("capabilities");
        foreach (var name in new[] { "completions", "embeddings", "chatCompletions", "fineTuning" })
        {
            Assert.Equal(enabled, capabilities.GetProperty(name).GetBoolean());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Completion_IncludesDefaultValues(int value)
    {
        var result = new OpenAiCompletionsCreateCommand.OpenAiCompletionsCreateCommandResult("", new(value, value, value));

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiCompletionsCreateCommandResult);

        Assert.Equal("", output.GetProperty("completionText").GetString());
        var usage = output.GetProperty("usageInfo");
        Assert.Equal(value, usage.GetProperty("promptTokens").GetInt32());
        Assert.Equal(value, usage.GetProperty("completionTokens").GetInt32());
        Assert.Equal(value, usage.GetProperty("totalTokens").GetInt32());
    }

    [Fact]
    public void KnowledgeIndexes_PreserveNullValuesAndEmptyCollections()
    {
        var list = new KnowledgeIndexListCommand.KnowledgeIndexListCommandResult(
            [new() { Name = "", Tags = new() { ["empty"] = "", ["missing"] = null } }]);
        var schema = new KnowledgeIndexSchemaCommand.KnowledgeIndexSchemaCommandResult(
            new() { Name = "", Tags = new() });

        var index = JsonSerializer.SerializeToElement(list,
            FoundryExtensionsJsonContext.Default.KnowledgeIndexListCommandResult).GetProperty("indexes")[0];
        Assert.Equal("", index.GetProperty("name").GetString());
        Assert.False(index.TryGetProperty("type", out _));
        Assert.Equal("", index.GetProperty("tags").GetProperty("empty").GetString());
        Assert.Equal(JsonValueKind.Null, index.GetProperty("tags").GetProperty("missing").ValueKind);
        var schemaOutput = JsonSerializer.SerializeToElement(schema,
            FoundryExtensionsJsonContext.Default.KnowledgeIndexSchemaCommandResult).GetProperty("schema");
        Assert.Empty(schemaOutput.GetProperty("tags").EnumerateObject());
    }

    [Fact]
    public void ResourceGet_PreservesNullableZeroAndEmptyCollections()
    {
        var result = new ResourceGetCommand.ResourceGetCommandResult([
            new() { ResourceName = "", Deployments = [new() { SkuCapacity = 0 }, new()] },
            new() { Deployments = [] }
        ]);

        var resources = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.ResourceGetCommandResult).GetProperty("resources");
        Assert.Equal("", resources[0].GetProperty("resourceName").GetString());
        Assert.False(resources[0].TryGetProperty("resourceGroup", out _));
        var deployments = resources[0].GetProperty("deployments");
        Assert.Equal(0, deployments[0].GetProperty("skuCapacity").GetInt32());
        Assert.False(deployments[1].TryGetProperty("skuCapacity", out _));
        Assert.Empty(resources[1].GetProperty("deployments").EnumerateArray());
    }

    [Fact]
    public void ChatCompletionSchema_PreservesPropertyNames()
    {
        var schema = FoundryExtensionsJsonContext.Default.OpenAiChatCompletionsCreateCommandResult.GetJsonSchemaAsNode();
        Assert.Equal(["result", "resourceName", "deploymentName"],
            schema["properties"]!.AsObject().Select(property => property.Key));
        var result = schema["properties"]!["result"]!["properties"]!;
        Assert.NotNull(result["system_fingerprint"]);
        Assert.Null(result["systemFingerprint"]);
        var choice = result["choices"]!["items"]!;
        Assert.NotNull(choice["properties"]!["index"]);
        Assert.NotNull(choice["properties"]!["finish_reason"]);
        Assert.NotNull(choice["properties"]!["message"]!["properties"]!["function_call"]);
        Assert.NotNull(choice["properties"]!["message"]!["properties"]!["tool_calls"]);
        Assert.Equal(["prompt_tokens", "completion_tokens", "total_tokens"],
            result["usage"]!["properties"]!.AsObject().Select(property => property.Key));
    }
}
