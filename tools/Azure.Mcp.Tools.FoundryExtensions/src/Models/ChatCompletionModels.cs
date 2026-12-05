// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

public sealed record ChatCompletionResult(
    string Id,
    string Object,
    long Created,
    string Model,
    List<ChatCompletionChoice> Choices,
    ChatCompletionUsageInfo Usage,
    [property: JsonPropertyName("system_fingerprint")] string? SystemFingerprint
);

public sealed record ChatCompletionChoice(
    int Index,
    ChatCompletionMessage Message,
    [property: JsonPropertyName("finish_reason")] string? FinishReason,
    [property: JsonPropertyName("logprobs")] object? LogProbs);

public sealed record ChatCompletionMessage(
    string Role,
    string? Content,
    string? Name,
    [property: JsonPropertyName("function_call")] object? FunctionCall,
    [property: JsonPropertyName("tool_calls")] object? ToolCalls);

public sealed record ChatCompletionUsageInfo(
    [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
    [property: JsonPropertyName("completion_tokens")] int CompletionTokens,
    [property: JsonPropertyName("total_tokens")] int TotalTokens);

public sealed record ChatCompletionCreateResult(
    ChatCompletionResult Result);
