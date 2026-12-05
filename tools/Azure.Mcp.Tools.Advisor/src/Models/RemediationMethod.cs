// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// A human-readable remediation method (e.g. Azure CLI) with parameters, ordered steps, and verification.
/// </summary>
public sealed record RemediationMethod
{
    public string? Heading { get; init; }

    public string? Method { get; init; }

    public string? Relation { get; init; }

    public bool? Executable { get; init; }

    public List<RemediationParameter>? Parameters { get; init; }

    public List<RemediationStep>? Steps { get; init; }

    public string? Verification { get; init; }

    public string? Confidence { get; init; }

    public List<RemediationCheck>? Checks { get; init; }
}
