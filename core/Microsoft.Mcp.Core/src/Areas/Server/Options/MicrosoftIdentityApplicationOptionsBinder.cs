// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Configuration;
using Microsoft.Identity.Abstractions;

namespace Microsoft.Mcp.Core.Areas.Server.Options;

/// <summary>
/// Binds the <c>AzureAd</c> configuration section to <see cref="MicrosoftIdentityApplicationOptions"/> without
/// using the configuration binding source generator on the whole options graph.
/// </summary>
/// <remarks>
/// Microsoft.Identity.Abstractions 12 made <see cref="CredentialDescription.Certificate"/> (an
/// <see cref="System.Security.Cryptography.X509Certificates.X509Certificate2"/>) publicly settable. The source
/// generator can't bind that type and fails the build, and those values are meant to be set in code anyway.
/// This binder reads the configuration-friendly properties directly and leaves the rest to the generator.
/// When Microsoft.Identity.Abstractions adds a property, <c>MicrosoftIdentityApplicationOptionsBinderTests</c>
/// fails until the property is bound here or added to that test's list of skipped properties.
/// </remarks>
internal static class MicrosoftIdentityApplicationOptionsBinder
{
    public static void Bind(IConfiguration section, MicrosoftIdentityApplicationOptions options)
    {
        options.Name = section[nameof(options.Name)] ?? options.Name;
        options.Instance = section[nameof(options.Instance)] ?? options.Instance;
        options.TenantId = section[nameof(options.TenantId)] ?? options.TenantId;
        options.Authority = section[nameof(options.Authority)] ?? options.Authority;
        options.AppHomeTenantId = section[nameof(options.AppHomeTenantId)] ?? options.AppHomeTenantId;
        options.AzureRegion = section[nameof(options.AzureRegion)] ?? options.AzureRegion;
        options.ClientId = section[nameof(options.ClientId)] ?? options.ClientId;
        options.Audience = section[nameof(options.Audience)] ?? options.Audience;
        options.Domain = section[nameof(options.Domain)] ?? options.Domain;
        options.EditProfilePolicyId = section[nameof(options.EditProfilePolicyId)] ?? options.EditProfilePolicyId;
        options.SignUpSignInPolicyId = section[nameof(options.SignUpSignInPolicyId)] ?? options.SignUpSignInPolicyId;
        options.ResetPasswordPolicyId = section[nameof(options.ResetPasswordPolicyId)] ?? options.ResetPasswordPolicyId;
        options.ResetPasswordPath = section[nameof(options.ResetPasswordPath)] ?? options.ResetPasswordPath;
        options.ErrorPath = section[nameof(options.ErrorPath)] ?? options.ErrorPath;

        options.SendX5C = GetBool(section, nameof(options.SendX5C), options.SendX5C);
        options.EnablePiiLogging = GetBool(section, nameof(options.EnablePiiLogging), options.EnablePiiLogging);
        options.WithSpaAuthCode = GetBool(section, nameof(options.WithSpaAuthCode), options.WithSpaAuthCode);
        options.AllowWebApiToBeAuthorizedByACL = GetBool(section, nameof(options.AllowWebApiToBeAuthorizedByACL), options.AllowWebApiToBeAuthorizedByACL);

        options.Audiences = section.GetSection(nameof(options.Audiences)).Get<string[]>() ?? options.Audiences;
        options.ClientCapabilities = section.GetSection(nameof(options.ClientCapabilities)).Get<string[]>() ?? options.ClientCapabilities;
        options.ExtraQueryParameters = section.GetSection(nameof(options.ExtraQueryParameters)).Get<Dictionary<string, string>>() ?? options.ExtraQueryParameters;

        options.ClientCredentials = GetCredentials(section, nameof(options.ClientCredentials)) ?? options.ClientCredentials;
        options.TokenDecryptionCredentials = GetCredentials(section, nameof(options.TokenDecryptionCredentials)) ?? options.TokenDecryptionCredentials;
    }

    private static CredentialDescription[]? GetCredentials(IConfiguration section, string key) =>
        GetSection(section, key)?.GetChildren().Select(BindCredential).ToArray();

    private static CredentialDescription BindCredential(IConfigurationSection section)
    {
        var credential = new CredentialDescription
        {
            Algorithm = section[nameof(CredentialDescription.Algorithm)],
            KeyVaultUrl = section[nameof(CredentialDescription.KeyVaultUrl)],
            CertificateStorePath = section[nameof(CredentialDescription.CertificateStorePath)],
            CertificateDistinguishedName = section[nameof(CredentialDescription.CertificateDistinguishedName)],
            CertificateSubjectName = section[nameof(CredentialDescription.CertificateSubjectName)],
            KeyVaultCertificateName = section[nameof(CredentialDescription.KeyVaultCertificateName)],
            CertificateThumbprint = section[nameof(CredentialDescription.CertificateThumbprint)],
            CertificateDiskPath = section[nameof(CredentialDescription.CertificateDiskPath)],
            CertificatePassword = section[nameof(CredentialDescription.CertificatePassword)],
            Base64EncodedValue = section[nameof(CredentialDescription.Base64EncodedValue)],
            ClientSecret = section[nameof(CredentialDescription.ClientSecret)],
            ManagedIdentityClientId = section[nameof(CredentialDescription.ManagedIdentityClientId)],
            SignedAssertionFileDiskPath = section[nameof(CredentialDescription.SignedAssertionFileDiskPath)],
            TokenExchangeAuthority = section[nameof(CredentialDescription.TokenExchangeAuthority)],
            TokenExchangeUrl = section[nameof(CredentialDescription.TokenExchangeUrl)],
            CustomSignedAssertionProviderName = section[nameof(CredentialDescription.CustomSignedAssertionProviderName)],
            DecryptKeysAuthenticationOptions = section.GetSection(nameof(CredentialDescription.DecryptKeysAuthenticationOptions)).Get<AuthorizationHeaderProviderOptions>(),
            CustomSignedAssertionProviderData = section.GetSection(nameof(CredentialDescription.CustomSignedAssertionProviderData)).Get<Dictionary<string, object>>(),
        };

        credential.Skip = GetBool(section, nameof(CredentialDescription.Skip), credential.Skip);
        credential.UseBoundCredential = GetBool(section, nameof(CredentialDescription.UseBoundCredential), credential.UseBoundCredential);

        if (section[nameof(CredentialDescription.SourceType)] is { Length: > 0 } sourceType)
        {
            credential.SourceType = Enum.Parse<CredentialSource>(sourceType, ignoreCase: true);
        }

        return credential;
    }

    // Like the configuration binding generator, leave the current value when a non-string setting is empty.
    private static bool GetBool(IConfiguration section, string key, bool current) =>
        section[key] is { Length: > 0 } value ? bool.Parse(value) : current;

    private static IConfigurationSection? GetSection(IConfiguration section, string key)
    {
        IConfigurationSection child = section.GetSection(key);
        return child.Exists() ? child : null;
    }
}
