// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Configuration;
using Microsoft.Identity.Abstractions;

namespace Microsoft.Mcp.Core.Areas.Server.Options;

/// <summary>
/// <see cref="MicrosoftIdentityApplicationOptions"/> whose credential lists use
/// <see cref="BindableCredentialDescription"/>, so the configuration binding source generator can bind them.
/// </summary>
internal sealed class BindableMicrosoftIdentityApplicationOptions : MicrosoftIdentityApplicationOptions
{
    public new IEnumerable<BindableCredentialDescription>? ClientCredentials
    {
        get => (IEnumerable<BindableCredentialDescription>?)base.ClientCredentials;
        set => base.ClientCredentials = value;
    }

    public new IEnumerable<BindableCredentialDescription>? TokenDecryptionCredentials
    {
        get => (IEnumerable<BindableCredentialDescription>?)base.TokenDecryptionCredentials;
        set => base.TokenDecryptionCredentials = value;
    }

    /// <summary>
    /// Binds <paramref name="section"/> to <paramref name="options"/>, which must have been created by
    /// <see cref="BindableMicrosoftIdentityApplicationOptionsFactory"/>.
    /// </summary>
    public static void Bind(IConfiguration section, MicrosoftIdentityApplicationOptions options)
    {
        // Bind through a typed local. The source generator ignores casts and would otherwise bind the base type.
        var bindableOptions = (BindableMicrosoftIdentityApplicationOptions)options;
        section.Bind(bindableOptions);
    }
}
