// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Identity.Abstractions;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Areas.Server.Options;

public sealed class MicrosoftIdentityApplicationOptionsBinderTests
{
    // Properties that are set in code, not configuration. Add a property here only if it can't come from configuration.
    private static readonly HashSet<string> s_skippedCredentialProperties =
    [
        nameof(CredentialDescription.Certificate),
        nameof(CredentialDescription.CachedValue),
    ];

    [Fact]
    public void Bind_BindsRemoteOnBehalfOfConfiguration()
    {
        var section = CreateSection(new()
        {
            ["Instance"] = "https://login.microsoftonline.us/",
            ["TenantId"] = "tenant-id",
            ["ClientId"] = "client-id",
            ["ClientCredentials:0:SourceType"] = "SignedAssertionFromManagedIdentity",
            ["ClientCredentials:0:ManagedIdentityClientId"] = "managed-identity-client-id",
            ["ClientCredentials:0:TokenExchangeUrl"] = "api://AzureADTokenExchangeUSGov",
        });
        var options = new MicrosoftIdentityApplicationOptions();

        MicrosoftIdentityApplicationOptionsBinder.Bind(section, options);

        Assert.Equal("https://login.microsoftonline.us/", options.Instance);
        Assert.Equal("tenant-id", options.TenantId);
        Assert.Equal("client-id", options.ClientId);
        var credential = Assert.Single(options.ClientCredentials!);
        Assert.Equal(CredentialSource.SignedAssertionFromManagedIdentity, credential.SourceType);
        Assert.Equal("managed-identity-client-id", credential.ManagedIdentityClientId);
        Assert.Equal("api://AzureADTokenExchangeUSGov", credential.TokenExchangeUrl);
    }

    [Fact]
    public void Bind_EmptySection_LeavesDefaults()
    {
        var options = new MicrosoftIdentityApplicationOptions();

        MicrosoftIdentityApplicationOptionsBinder.Bind(CreateSection([]), options);

        Assert.Null(options.ClientId);
        Assert.Null(options.ClientCredentials);
        Assert.Null(options.Audiences);
        Assert.False(options.SendX5C);
    }

    [Fact]
    public void Bind_EmptyNonStringValues_LeavesDefaults()
    {
        var section = CreateSection(new()
        {
            ["SendX5C"] = "",
            ["ClientCredentials:0:SourceType"] = "",
            ["ClientCredentials:0:Skip"] = "",
        });
        var options = new MicrosoftIdentityApplicationOptions();

        MicrosoftIdentityApplicationOptionsBinder.Bind(section, options);

        Assert.False(options.SendX5C);
        var credential = Assert.Single(options.ClientCredentials!);
        Assert.Equal(new CredentialDescription().SourceType, credential.SourceType);
        Assert.False(credential.Skip);
    }

    // Fails when Microsoft.Identity.Abstractions adds a settable property that the binder doesn't handle.
    [Fact]
    public void Bind_BindsEverySettableProperty()
    {
        var values = new Dictionary<string, string?>();
        var optionProperties = GetSettableProperties(typeof(MicrosoftIdentityApplicationOptions))
            .Where(p => p.Name is not nameof(MicrosoftIdentityApplicationOptions.ClientCredentials)
                and not nameof(MicrosoftIdentityApplicationOptions.TokenDecryptionCredentials))
            .ToList();
        var credentialProperties = GetSettableProperties(typeof(CredentialDescription))
            .Where(p => !s_skippedCredentialProperties.Contains(p.Name))
            .ToList();

        foreach (var property in optionProperties)
        {
            AddValue(values, property.Name, property);
        }

        foreach (var property in credentialProperties)
        {
            AddValue(values, $"ClientCredentials:0:{property.Name}", property);
            AddValue(values, $"TokenDecryptionCredentials:0:{property.Name}", property);
        }

        var options = new MicrosoftIdentityApplicationOptions();
        MicrosoftIdentityApplicationOptionsBinder.Bind(CreateSection(values), options);

        foreach (var property in optionProperties)
        {
            AssertBound(property, options);
        }

        foreach (var property in credentialProperties)
        {
            AssertBound(property, Assert.Single(options.ClientCredentials!));
            AssertBound(property, Assert.Single(options.TokenDecryptionCredentials!));
        }
    }

    private static IConfigurationSection CreateSection(Dictionary<string, string?> values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(kvp => $"AzureAd:{kvp.Key}", kvp => kvp.Value))
            .Build()
            .GetSection("AzureAd");

    private static IEnumerable<PropertyInfo> GetSettableProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.SetMethod?.IsPublic == true);

    private static void AddValue(Dictionary<string, string?> values, string key, PropertyInfo property)
    {
        Type type = property.PropertyType;
        if (type == typeof(string))
        {
            values[key] = $"value-{property.Name}";
        }
        else if (type == typeof(bool))
        {
            values[key] = "true";
        }
        else if (type == typeof(CredentialSource))
        {
            values[key] = nameof(CredentialSource.KeyVault);
        }
        else if (type == typeof(IEnumerable<string>))
        {
            values[$"{key}:0"] = $"value-{property.Name}";
        }
        else if (type == typeof(IDictionary<string, string>) || type == typeof(Dictionary<string, object>))
        {
            values[$"{key}:key"] = $"value-{property.Name}";
        }
        else if (type == typeof(AuthorizationHeaderProviderOptions))
        {
            values[$"{key}:BaseUrl"] = $"value-{property.Name}";
        }
        else
        {
            Assert.Fail($"Unhandled property '{property.DeclaringType!.Name}.{property.Name}' of type '{type}'. " +
                "Bind it in MicrosoftIdentityApplicationOptionsBinder, then cover its type here.");
        }
    }

    private static void AssertBound(PropertyInfo property, object instance)
    {
        object? value = property.GetValue(instance);
        string expected = $"value-{property.Name}";
        switch (value)
        {
            case string s:
                Assert.Equal(expected, s);
                break;
            case bool b:
                Assert.True(b, property.Name);
                break;
            case CredentialSource source:
                Assert.Equal(CredentialSource.KeyVault, source);
                break;
            case IDictionary<string, string> stringDictionary:
                Assert.Equal(expected, stringDictionary["key"]);
                break;
            case IDictionary<string, object> objectDictionary:
                Assert.Equal(expected, objectDictionary["key"]);
                break;
            case IEnumerable<string> strings:
                Assert.Equal(expected, Assert.Single(strings));
                break;
            case AuthorizationHeaderProviderOptions headerOptions:
                Assert.Equal(expected, headerOptions.BaseUrl);
                break;
            default:
                Assert.Fail($"Property '{property.Name}' was not bound.");
                break;
        }
    }
}
