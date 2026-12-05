// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Sql.Models;

public record SqlServer(
    string Name,
    string? FullyQualifiedDomainName,
    string Location,
    string ResourceGroup,
    string Subscription,
    string? AdministratorLogin,
    string? Version,
    string? State,
    string? PublicNetworkAccess,
    Dictionary<string, string>? Tags
);
