// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResilienceManagement.Models;

public sealed record RecoveryPlanIdentityInfo(
    string Type,
    IReadOnlyList<string> UserAssignedIdentityResourceIds);
