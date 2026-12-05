// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanUpdateResourcesResult(
    IReadOnlyList<RecoveryPlanUpdateResourcesFailedResource> FailedResources);
