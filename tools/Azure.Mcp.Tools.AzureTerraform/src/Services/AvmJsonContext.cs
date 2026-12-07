// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureTerraform.Models;

namespace Azure.Mcp.Tools.AzureTerraform.Services;

[JsonSerializable(typeof(GitHubRelease))]
[JsonSerializable(typeof(List<GitHubRelease>))]
#pragma warning disable MCPJSON001, MCPJSON002 // Existing JSON contract; remove when migrated.
internal partial class AvmJsonContext : JsonSerializerContext;
#pragma warning restore MCPJSON001, MCPJSON002
