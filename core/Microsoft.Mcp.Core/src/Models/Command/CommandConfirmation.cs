// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Models.Command;

/// <summary>
/// Server-prepared consent for a validated operation. Scope must identify all effective
/// parameters, and the deadline must come from the acquired Azure credential, not client input.
/// The message must not include message bodies or other secret content.
/// </summary>
public sealed record CommandConfirmation(string Message, string Scope, DateTimeOffset CredentialExpiresOn);
