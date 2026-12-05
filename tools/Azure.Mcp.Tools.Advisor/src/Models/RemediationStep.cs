// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// A single ordered step within a remediation method.
/// </summary>
public sealed record RemediationStep
{
    public string? Number { get; init; }

    public string? Text { get; init; }

    public string? Kind { get; init; }

    public string? Command { get; init; }

    public string? SourceUrl { get; init; }
}
