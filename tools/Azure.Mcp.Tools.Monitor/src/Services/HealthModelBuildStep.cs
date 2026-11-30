// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>What a build does to one resource. <see cref="Body"/> is what the SDK sends for a create or an update.</summary>
internal sealed record HealthModelBuildStep(HealthModelKind Kind, string Name, HealthModelBuildAction Action, JsonObject? Body = null);
