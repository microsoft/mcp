// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

public sealed record CompletionResult(
    [property: JsonPropertyName("completionText")] string CompletionText,
    [property: JsonPropertyName("usageInfo")] CompletionUsageInfo UsageInfo);

public sealed record CompletionUsageInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: JsonPropertyName("promptTokens")] int PromptTokens,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: JsonPropertyName("completionTokens")] int CompletionTokens,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: JsonPropertyName("totalTokens")] int TotalTokens);
