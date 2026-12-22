// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Storage.Models;

// Storage account firewall configuration (ARM "networkAcls").
public sealed record StorageAccountNetworkRuleSet(
    string? DefaultAction,
    string? Bypass,
    List<StorageAccountIpRule>? IpRules,
    List<StorageAccountVirtualNetworkRule>? VirtualNetworkRules,
    List<StorageAccountResourceAccessRule>? ResourceAccessRules);
