// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanUpdateResourcesResult(
    IReadOnlyList<RecoveryPlanUpdateResourcesFailedResource> FailedResources);
