// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanGroupInfo(
    string GroupUniqueId,
    int OrderId,
    string Description);
