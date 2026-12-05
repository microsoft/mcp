// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.Grafana.Models;

public record GrafanaWorkspace(
    string? Name,
    string? ResourceGroupName,
    string? SubscriptionId,
    string? Location,
    string? Sku,
    string? ProvisioningState,
    string? Endpoint,
    string? ZoneRedundancy,
    string? PublicNetworkAccess,
    string? GrafanaVersion,
    ManagedIdentityInfo? Identity,
    IDictionary<string, string>? Tags
);
