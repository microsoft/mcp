// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

public sealed record CompletionResult(
    string CompletionText,
    CompletionUsageInfo UsageInfo);

public sealed record CompletionUsageInfo(
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens);
