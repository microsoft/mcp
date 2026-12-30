// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Models;

/// <summary>
/// Binding supplied by trusted server code, not by client identity metadata.
/// Scope identifies the resolved operation and its effective parameters.
/// Caller is supplied when the operation requires caller binding; its absence is also authenticated.
/// </summary>
public sealed record ContinuationBinding(
    string Purpose,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Caller,
    string Scope);
