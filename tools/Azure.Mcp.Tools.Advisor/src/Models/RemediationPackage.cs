// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// ARM resource envelope returned by the
/// <c>GET /providers/Microsoft.Advisor/remediations/{recommendationTypeId}</c> operation.
/// </summary>
public sealed record RemediationPackage
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public string? Type { get; init; }

    public RemediationProperties? Properties { get; init; }
}
