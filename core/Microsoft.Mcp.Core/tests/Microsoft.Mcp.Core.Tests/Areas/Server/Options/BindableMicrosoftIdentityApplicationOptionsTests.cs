// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Abstractions;
using Microsoft.Identity.Web;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Areas.Server.Options;

public sealed class BindableMicrosoftIdentityApplicationOptionsTests
{
    [Fact]
    public void Bind_BindsRemoteOnBehalfOfConfiguration()
    {
        var options = GetBearerOptions(new()
        {
            ["Instance"] = "https://login.microsoftonline.us/",
            ["TenantId"] = "tenant-id",
            ["ClientId"] = "client-id",
            ["ClientCredentials:0:SourceType"] = "SignedAssertionFromManagedIdentity",
            ["ClientCredentials:0:ManagedIdentityClientId"] = "managed-identity-client-id",
            ["ClientCredentials:0:TokenExchangeUrl"] = "api://AzureADTokenExchangeUSGov",
            ["TokenDecryptionCredentials:0:SourceType"] = "KeyVault",
            ["TokenDecryptionCredentials:0:KeyVaultUrl"] = "https://vault.vault.azure.net/",
        });

        Assert.Equal("https://login.microsoftonline.us/", options.Instance);
        Assert.Equal("tenant-id", options.TenantId);
        Assert.Equal("client-id", options.ClientId);
        var credential = Assert.Single(options.ClientCredentials!);
        Assert.Equal(CredentialSource.SignedAssertionFromManagedIdentity, credential.SourceType);
        Assert.Equal("managed-identity-client-id", credential.ManagedIdentityClientId);
        Assert.Equal("api://AzureADTokenExchangeUSGov", credential.TokenExchangeUrl);
        var decryptionCredential = Assert.Single(options.TokenDecryptionCredentials!);
        Assert.Equal(CredentialSource.KeyVault, decryptionCredential.SourceType);
        Assert.Equal("https://vault.vault.azure.net/", decryptionCredential.KeyVaultUrl);
    }

    [Fact]
    public void Bind_EmptyNonStringValues_LeavesDefaults()
    {
        var options = GetBearerOptions(new()
        {
            ["SendX5C"] = "",
            ["ClientCredentials:0:SourceType"] = "",
            ["ClientCredentials:0:Skip"] = "",
        });

        Assert.False(options.SendX5C);
        var credential = Assert.Single(options.ClientCredentials!);
        Assert.Equal(new CredentialDescription().SourceType, credential.SourceType);
        Assert.False(credential.Skip);
    }

    // Mirrors the AzureAd registration in ServerStartCommand.
    private static MicrosoftIdentityApplicationOptions GetBearerOptions(Dictionary<string, string?> values)
    {
        var azureAdSection = new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(kvp => $"AzureAd:{kvp.Key}", kvp => kvp.Value))
            .Build()
            .GetSection("AzureAd");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTransient<IOptionsFactory<MicrosoftIdentityApplicationOptions>, BindableMicrosoftIdentityApplicationOptionsFactory>();
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApiAot(
                options => BindableMicrosoftIdentityApplicationOptions.Bind(azureAdSection, options),
                JwtBearerDefaults.AuthenticationScheme,
                configureJwtBearerOptions: null);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptionsMonitor<MicrosoftIdentityApplicationOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }
}
