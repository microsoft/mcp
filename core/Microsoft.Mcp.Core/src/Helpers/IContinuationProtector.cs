// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Mcp.Core.Models;

namespace Microsoft.Mcp.Core.Helpers;

/// <summary>
/// Protects opaque continuation state under the host's configured keys and server-validated scope.
/// Does not configure a key repository, generate fallback keys, or enforce single-use consumption.
/// </summary>
public interface IContinuationProtector
{
    /// <summary>
    /// Returns a protected token and its actual credential/key-bounded expiry.
    /// The expiry must be returned alongside a client pagination token.
    /// </summary>
    (string Token, DateTimeOffset ExpiresOn) Protect(
        JsonElement state, ContinuationBinding binding, DateTimeOffset credentialExpiresOn);

    /// <summary>
    /// Restores state only while its protected lifetime, key, and supplied binding remain valid.
    /// </summary>
    JsonElement Unprotect(string token, ContinuationBinding binding);
}
