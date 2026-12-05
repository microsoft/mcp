// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanUpdateResourcesFailedResource(
    string RecoveryResourceId,
    string RecoveryResourceUniqueId,
    string? AzureResourceId,
    RecoveryPlanUpdateResourcesError? Error);
