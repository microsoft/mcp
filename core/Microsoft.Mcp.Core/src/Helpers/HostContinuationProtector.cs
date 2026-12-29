// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Mcp.Core.Models;

namespace Microsoft.Mcp.Core.Helpers;

internal sealed class HostContinuationProtector(
    Func<ContinuationProtector> createProtector,
    Func<IDataProtector> createKeyRingProtector,
    TimeProvider timeProvider,
    string applicationDiscriminator) : IContinuationProtector
{
    private readonly Lazy<ContinuationProtector> _protector = new(createProtector);
    private readonly Lazy<IDataProtector> _keyRingProtector = new(createKeyRingProtector);

    public (string Token, DateTimeOffset ExpiresOn) Protect(
        JsonElement state, ContinuationBinding binding, DateTimeOffset credentialExpiresOn)
    {
        ContinuationProtector.ValidateBinding(binding);
        if (credentialExpiresOn <= timeProvider.GetUtcNow())
        {
            throw new CryptographicException("The issuing credential has expired.");
        }

        // Use the public framework lifecycle for key initialization and rotation.
        // The continuation primitive independently enforces the selected key's retirement.
        _ = _keyRingProtector.Value.Protect([]);
        return _protector.Value.Protect(state, BindHost(binding), credentialExpiresOn);
    }

    public JsonElement Unprotect(string token, ContinuationBinding binding)
    {
        ContinuationProtector.ValidateBinding(binding);
        return _protector.Value.Unprotect(token, BindHost(binding));
    }

    private ContinuationBinding BindHost(ContinuationBinding binding) => binding with
    {
        Purpose = $"microsoft.mcp.host-continuation.v1:{applicationDiscriminator.Length}:{applicationDiscriminator}:{binding.Purpose}"
    };
}
