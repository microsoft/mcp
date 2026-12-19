// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Identity.Abstractions;

namespace Microsoft.Mcp.Core.Areas.Server.Options;

/// <summary>
/// A <see cref="CredentialDescription"/> that the configuration binding source generator can bind.
/// </summary>
/// <remarks>
/// Microsoft.Identity.Abstractions 12 made <see cref="CredentialDescription.Certificate"/> publicly settable. The
/// source generator can't bind <see cref="System.Security.Cryptography.X509Certificates.X509Certificate2"/>, so this
/// type hides that property from the generator. Certificates are set in code, not configuration.
/// </remarks>
internal sealed class BindableCredentialDescription : CredentialDescription
{
    private new string? Certificate => null;
}
