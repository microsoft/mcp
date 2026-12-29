// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

public sealed record EmbeddingResult(
    string Object,
    List<EmbeddingData> Data,
    string Model,
    EmbeddingUsageInfo Usage);

public sealed record EmbeddingData(
    string Object,
    int Index,
    float[] Embedding);

public sealed record EmbeddingUsageInfo(
    [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
    [property: JsonPropertyName("total_tokens")] int TotalTokens);
