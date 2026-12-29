// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Sql.Models;

/// <summary>
/// Represents an Azure SQL Server firewall rule.
/// </summary>
public record SqlServerFirewallRule(
    string Name,
    string Id,
    string Type,
    string? StartIpAddress,
    string? EndIpAddress
);
