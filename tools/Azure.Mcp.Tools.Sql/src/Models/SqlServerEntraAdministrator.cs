// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Sql.Models;

/// <summary>
/// Represents an Azure SQL Server Microsoft Entra ID administrator.
/// </summary>
public record SqlServerEntraAdministrator(
    string Name,
    string Id,
    string Type,
    string? AdministratorType,
    string? Login,
    string? Sid,
    string? TenantId,
    [property: JsonPropertyName("azureADOnlyAuthentication")] bool? AzureADOnlyAuthentication
);
