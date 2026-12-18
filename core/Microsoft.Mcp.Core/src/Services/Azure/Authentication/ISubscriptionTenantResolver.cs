// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Services.Azure.Authentication;

/// <summary>
/// Finds the Microsoft Entra tenant that owns an Azure subscription.
/// </summary>
public interface ISubscriptionTenantResolver
{
    /// <summary>
    /// Gets the tenant ID that owns <paramref name="subscriptionId"/>, or <see langword="null"/> when it can't be determined.
    /// </summary>
    /// <param name="subscriptionId">The subscription ID (a GUID).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<string?> GetTenantIdAsync(string subscriptionId, CancellationToken cancellationToken);
}
