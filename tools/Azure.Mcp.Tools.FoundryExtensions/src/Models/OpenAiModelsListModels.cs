// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.FoundryExtensions.Models;

public sealed record OpenAiModelsListResult(
    List<OpenAiModelDeployment> Models,
    string ResourceName);

public sealed record OpenAiModelDeployment(
    string DeploymentName,
    string ModelName,
    string? ModelVersion,
    string? ScaleType,
    int? Capacity,
    string? ProvisioningState,
    DateTime? CreatedAt,
    DateTime? UpdatedAt,
    OpenAiModelCapabilities? Capabilities);

public sealed record OpenAiModelCapabilities(
    bool Completions,
    bool Embeddings,
    bool ChatCompletions,
    bool FineTuning);
