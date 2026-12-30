// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Models.Command;

/// <summary>
/// A sanitized error for a structured-content command. Correlation identifiers are server-generated.
/// Category is validation, authentication, authorization, transient, permanent, ambiguous, or internal.
/// </summary>
public sealed record NormalizedError(
    string Code,
    string Category,
    bool Retryable,
    string Message,
    string CorrelationId,
    string Stage);
