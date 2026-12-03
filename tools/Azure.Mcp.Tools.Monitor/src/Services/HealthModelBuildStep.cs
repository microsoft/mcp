// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

internal sealed record HealthModelBuildStep(HealthModelKind Kind, string Name, HealthModelBuildAction Action, JsonObject? Body = null);
