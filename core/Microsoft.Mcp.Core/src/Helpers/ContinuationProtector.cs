// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// cspell:ignore ciphertext

using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Models;

namespace Microsoft.Mcp.Core.Helpers;

/// <summary>
/// Protects continuation state using keys supplied by the host's Data Protection repository.
/// Does not create keys, configure storage, or make continuations single-use.
/// </summary>
internal sealed class ContinuationProtector(IKeyManager keyManager, TimeProvider timeProvider) : IContinuationProtector
{
    private const byte Version = 1;
    private const int HeaderLength = 1 + 16;

    public (string Token, DateTimeOffset ExpiresOn) Protect(
        JsonElement state, ContinuationBinding binding, DateTimeOffset credentialExpiresOn)
    {
        ValidateBinding(binding);
        var keys = keyManager.GetAllKeys();
        var now = timeProvider.GetUtcNow();
        var key = keys
            .Where(candidate => !candidate.IsRevoked && candidate.ActivationDate <= now && candidate.ExpirationDate > now)
            .OrderByDescending(candidate => candidate.ActivationDate)
            .ThenBy(candidate => candidate.KeyId)
            .FirstOrDefault()
            ?? throw new CryptographicException("No active continuation protection key is available.");
        var expiresOn = credentialExpiresOn < key.ExpirationDate ? credentialExpiresOn : key.ExpirationDate;
        if (expiresOn <= now)
        {
            throw new CryptographicException("The issuing credential has expired.");
        }

        var encryptor = key.CreateEncryptor()
            ?? throw new CryptographicException("The continuation protection key has no encryptor.");
        byte[] header = new byte[HeaderLength];
        header[0] = Version;
        key.KeyId.TryWriteBytes(header.AsSpan(1));
        byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(
            new ProtectedContinuationPayload(expiresOn, state), ServerJsonContext.Default.ProtectedContinuationPayload);
        try
        {
            byte[] ciphertext = encryptor.Encrypt(plaintext, CreateAssociatedData(header, binding));
            byte[] token = new byte[HeaderLength + ciphertext.Length];
            header.CopyTo(token, 0);
            ciphertext.CopyTo(token, HeaderLength);
            if (key.IsRevoked || expiresOn <= timeProvider.GetUtcNow())
            {
                throw new CryptographicException("The continuation lifetime ended before issuance.");
            }

            return (Convert.ToBase64String(token), expiresOn);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public JsonElement Unprotect(string token, ContinuationBinding binding)
    {
        ValidateBinding(binding);
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(token);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException("The continuation is invalid.", ex);
        }

        if (bytes.Length <= HeaderLength || bytes[0] != Version)
        {
            throw new CryptographicException("The continuation format is unsupported.");
        }

        var keyId = new Guid(bytes.AsSpan(1, 16));
        var key = keyManager.GetAllKeys().SingleOrDefault(candidate => candidate.KeyId == keyId);
        var now = timeProvider.GetUtcNow();
        // Data Protection normally permits decrypting with expired keys. Continuations do not.
        if (key is null || key.IsRevoked || key.ActivationDate > now || key.ExpirationDate <= now)
        {
            throw new CryptographicException("The continuation protection key is unavailable or retired.");
        }

        var encryptor = key.CreateEncryptor()
            ?? throw new CryptographicException("The continuation protection key has no encryptor.");
        byte[] header = bytes.AsSpan(0, HeaderLength).ToArray();
        byte[] plaintext = encryptor.Decrypt(
            new ArraySegment<byte>(bytes, HeaderLength, bytes.Length - HeaderLength),
            CreateAssociatedData(header, binding));
        try
        {
            var payload = JsonSerializer.Deserialize(plaintext, ServerJsonContext.Default.ProtectedContinuationPayload)
                ?? throw new CryptographicException("The continuation payload is invalid.");
            if (key.IsRevoked || payload.ExpiresOn <= timeProvider.GetUtcNow() || payload.ExpiresOn > key.ExpirationDate)
            {
                throw new CryptographicException("The continuation has expired.");
            }

            return payload.State;
        }
        catch (JsonException ex)
        {
            throw new CryptographicException("The continuation payload is invalid.", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static byte[] CreateAssociatedData(byte[] header, ContinuationBinding binding)
    {
        byte[] scope = JsonSerializer.SerializeToUtf8Bytes(binding, ServerJsonContext.Default.ContinuationBinding);
        byte[] data = new byte[header.Length + scope.Length];
        header.CopyTo(data, 0);
        scope.CopyTo(data, header.Length);
        return data;
    }

    internal static void ValidateBinding(ContinuationBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentException.ThrowIfNullOrWhiteSpace(binding.Purpose);
        if (binding.Caller is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(binding.Caller);
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(binding.Scope);
    }
}
