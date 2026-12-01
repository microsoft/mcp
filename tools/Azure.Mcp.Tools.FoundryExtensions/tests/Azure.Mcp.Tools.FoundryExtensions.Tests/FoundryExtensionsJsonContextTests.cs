// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.FoundryExtensions.Commands;
using Xunit;

namespace Azure.Mcp.Tools.FoundryExtensions.Tests;

public sealed class FoundryExtensionsJsonContextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("fingerprint")]
    public void ChatCompletion_PreservesZeroValuesAndOpenAiNames_OmitsOnlyNulls(string? fingerprint)
    {
        var result = new OpenAiChatCompletionsCreateCommand.OpenAiChatCompletionsCreateCommandResult(
            new("chat-id", "chat.completion", 0, "model",
                [new(0, new("assistant", "", null, null, null), "stop", null)],
                new(0, 0, 0), fingerprint),
            "resource", "deployment");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiChatCompletionsCreateCommandResult);

        Assert.Equal(["result", "resourceName", "deploymentName"], output.EnumerateObject().Select(property => property.Name));
        var completion = output.GetProperty("result");
        Assert.Equal(0, completion.GetProperty("created").GetInt64());
        var choice = completion.GetProperty("choices")[0];
        Assert.Equal(["index", "message", "finish_reason"], choice.EnumerateObject().Select(property => property.Name));
        Assert.Equal(0, choice.GetProperty("index").GetInt32());
        Assert.Equal("stop", choice.GetProperty("finish_reason").GetString());
        var message = choice.GetProperty("message");
        Assert.Equal(["role", "content"], message.EnumerateObject().Select(property => property.Name));
        Assert.Equal("", message.GetProperty("content").GetString());
        var usage = completion.GetProperty("usage");
        Assert.Equal(["prompt_tokens", "completion_tokens", "total_tokens"], usage.EnumerateObject().Select(property => property.Name));
        Assert.All(usage.EnumerateObject(), property => Assert.Equal(0, property.Value.GetInt32()));
        Assert.Equal(fingerprint is not null, completion.TryGetProperty("system_fingerprint", out var value));
        if (fingerprint is not null)
        {
            Assert.Equal(fingerprint, value.GetString());
        }
    }

    [Fact]
    public void Embedding_PreservesZeroIndexAndTokenCounts()
    {
        var result = new OpenAiEmbeddingsCreateCommand.OpenAiEmbeddingsCreateCommandResult(
            new("list", [new("embedding", 0, [0f])], "model", new(0, 0)),
            "resource", "deployment", "input");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiEmbeddingsCreateCommandResult);

        var embedding = output.GetProperty("embeddingResult");
        Assert.Equal(0, embedding.GetProperty("data")[0].GetProperty("index").GetInt32());
        Assert.Equal(0f, embedding.GetProperty("data")[0].GetProperty("embedding")[0].GetSingle());
        Assert.Equal(0, embedding.GetProperty("usage").GetProperty("prompt_tokens").GetInt32());
        Assert.Equal(0, embedding.GetProperty("usage").GetProperty("total_tokens").GetInt32());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void ModelsList_PreservesFalseCapabilitiesAndNullableZero_OmitsNulls(int? capacity)
    {
        var result = new OpenAiModelsListCommand.OpenAiModelsListCommandResult(
            new([new("deployment", "model", null, null, capacity, null, null, null,
                new(false, false, false, false))], "resource"), "resource");

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiModelsListCommandResult);

        var model = output.GetProperty("modelsListResult").GetProperty("models")[0];
        Assert.False(model.TryGetProperty("modelVersion", out _));
        Assert.False(model.TryGetProperty("createdAt", out _));
        Assert.Equal(capacity.HasValue, model.TryGetProperty("capacity", out var value));
        if (capacity.HasValue)
        {
            Assert.Equal(0, value.GetInt32());
        }
        var capabilities = model.GetProperty("capabilities");
        Assert.Equal(["completions", "embeddings", "chatCompletions", "fineTuning"],
            capabilities.EnumerateObject().Select(property => property.Name));
        Assert.All(capabilities.EnumerateObject(), property => Assert.False(property.Value.GetBoolean()));
    }

    [Fact]
    public void Completion_PreservesZeroUsageWithCamelCaseNames()
    {
        var result = new OpenAiCompletionsCreateCommand.OpenAiCompletionsCreateCommandResult("", new(0, 0, 0));

        var output = JsonSerializer.SerializeToElement(result,
            FoundryExtensionsJsonContext.Default.OpenAiCompletionsCreateCommandResult);

        Assert.Equal("", output.GetProperty("completionText").GetString());
        var usage = output.GetProperty("usageInfo");
        Assert.Equal(["promptTokens", "completionTokens", "totalTokens"], usage.EnumerateObject().Select(property => property.Name));
        Assert.All(usage.EnumerateObject(), property => Assert.Equal(0, property.Value.GetInt32()));
    }

    [Fact]
    public void ChatCompletionSchema_PreservesWrapperAndOpenAiPropertyNames()
    {
        var schema = FoundryExtensionsJsonContext.Default.OpenAiChatCompletionsCreateCommandResult.GetJsonSchemaAsNode();

        Assert.Equal(["result", "resourceName", "deploymentName"],
            schema["properties"]!.AsObject().Select(property => property.Key));
        var result = schema["properties"]!["result"]!["properties"]!;
        Assert.NotNull(result["system_fingerprint"]);
        Assert.Null(result["systemFingerprint"]);
        var choice = result["choices"]!["items"]!;
        Assert.Contains("index", choice["required"]!.AsArray().Select(property => property!.GetValue<string>()));
        Assert.NotNull(choice["properties"]!["finish_reason"]);
        Assert.NotNull(choice["properties"]!["message"]!["properties"]!["function_call"]);
        Assert.NotNull(choice["properties"]!["message"]!["properties"]!["tool_calls"]);
        Assert.Equal(["prompt_tokens", "completion_tokens", "total_tokens"],
            result["usage"]!["properties"]!.AsObject().Select(property => property.Key));
    }
}
