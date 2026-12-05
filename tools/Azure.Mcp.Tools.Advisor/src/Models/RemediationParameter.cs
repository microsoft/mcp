// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// A parameter required by a remediation method.
/// </summary>
public sealed record RemediationParameter
{
    public string? Name { get; init; }

    public string? Description { get; init; }

    public string? Example { get; init; }

    public bool? Required { get; init; }
}
