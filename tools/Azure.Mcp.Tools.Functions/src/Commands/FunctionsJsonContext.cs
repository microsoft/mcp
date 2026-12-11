// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Functions.Commands.Template;
using Azure.Mcp.Tools.Functions.Models;

namespace Azure.Mcp.Tools.Functions.Commands;

/// <summary>
/// AOT-safe JSON serialization context for Functions commands, CDN manifest, and GitHub API.
/// </summary>
[JsonSerializable(typeof(Dictionary<string, RuntimeVersionInfo>))]
[JsonSerializable(typeof(FunctionTemplateResult))]
[JsonSerializable(typeof(GitHubTreeItem))]
[JsonSerializable(typeof(GitHubTreeResponse))]
[JsonSerializable(typeof(LanguageListResult))]
[JsonSerializable(typeof(List<GitHubTreeItem>))]
[JsonSerializable(typeof(ProjectTemplateResult))]
[JsonSerializable(typeof(TemplateGetCommand.TemplateGetCommandResult))]
[JsonSerializable(typeof(TemplateListResult))]
[JsonSerializable(typeof(TemplateManifest))]
[JsonSerializable(typeof(TemplateManifestEntry))]
[JsonSerializable(typeof(TemplateSummary))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class FunctionsJsonContext : JsonSerializerContext;
