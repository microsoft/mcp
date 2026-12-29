// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.FunctionApp.Models;

public record FunctionAppFlexConsumptionInfo(
    string? DeploymentStorageType,
    string? DeploymentStorageUrl,
    string? DeploymentStorageAuthenticationType,
    string? RuntimeName,
    string? RuntimeVersion,
    int? MaximumInstanceCount,
    int? InstanceMemoryMB);
