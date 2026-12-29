// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// cspell:ignore Dpapi

using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Helpers;

namespace Microsoft.Mcp.Core.Extensions;

/// <summary>
/// Registers continuation protection for explicitly managed repositories and MCP hosts.
/// </summary>
public static class ContinuationProtectionServiceCollectionExtensions
{
    /// <summary>
    /// Requires an independently configured Data Protection key manager.
    /// Existing protection and clock registrations are preserved.
    /// </summary>
    public static IServiceCollection AddProtectedContinuations(this IServiceCollection services)
    {
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.TryAddSingleton<IContinuationProtector, ContinuationProtector>();
        return services;
    }

    internal static IServiceCollection AddHostProtectedContinuations(this IServiceCollection services, string? keyDirectory = null)
    {
        if (keyDirectory is not null && !Path.IsPathFullyQualified(keyDirectory))
        {
            throw new ArgumentException("The protection key directory must be an absolute path.", nameof(keyDirectory));
        }

        services.AddDataProtection();
        if (keyDirectory is not null)
        {
            services.AddOptions<KeyManagementOptions>().Configure<ILoggerFactory>((options, loggerFactory) =>
            {
                if (options.XmlRepository is null)
                {
                    options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(keyDirectory), loggerFactory);
                    if (OperatingSystem.IsWindows() && options.XmlEncryptor is null)
                    {
                        options.XmlEncryptor = new DpapiXmlEncryptor(protectToLocalMachine: false, loggerFactory);
                    }
                }
            });
        }
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.TryAddSingleton<IContinuationProtector>(provider => new HostContinuationProtector(
            () => new ContinuationProtector(
                provider.GetRequiredService<IKeyManager>(), provider.GetRequiredService<TimeProvider>()),
            () =>
            {
                var options = provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
                if (options.XmlRepository is null && FileSystemXmlRepository.DefaultKeyStorageDirectory is null)
                {
                    throw new CryptographicException("A persistent host key repository must be configured.");
                }

                return provider.GetRequiredService<IDataProtectionProvider>()
                    .CreateProtector("Microsoft.Mcp.Core.ContinuationKeyRing.v1");
            },
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator ?? string.Empty));
        return services;
    }
}
