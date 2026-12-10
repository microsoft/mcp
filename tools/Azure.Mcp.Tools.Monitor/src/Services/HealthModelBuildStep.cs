// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

internal sealed record HealthModelBuildStep(HealthModelResourceType Type, string Name, HealthModelBuildAction Action, object? Data = null);
