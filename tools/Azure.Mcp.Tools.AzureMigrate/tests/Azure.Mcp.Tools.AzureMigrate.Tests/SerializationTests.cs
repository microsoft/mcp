// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.AzureMigrate.Commands;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Models;
using Xunit;

namespace Azure.Mcp.Tools.AzureMigrate.Tests;

public sealed class SerializationTests
{
    [Fact]
    public void MigrateProjectCreateContent_PreservesArmContract()
    {
        var content = new MigrateProjectCreateContent
        {
            Location = "eastus",
            Properties = new()
        };

        var json = JsonSerializer.Serialize(content, AzureMigrateSerializerContext.Default.MigrateProjectCreateContent);
        Assert.Equal("""{"location":"eastus","properties":{}}""", json);
        var restored = JsonSerializer.Deserialize(json, AzureMigrateSerializerContext.Default.MigrateProjectCreateContent);
        Assert.NotNull(restored);
        Assert.Equal("eastus", restored.Location);
        Assert.NotNull(restored.Properties);
        Assert.Equal("{}", JsonSerializer.Serialize(new MigrateProjectCreateContent(),
            AzureMigrateSerializerContext.Default.MigrateProjectCreateContent));
    }

    [Fact]
    public void PlatformLandingZoneParameters_PreservesNamesAndIgnoredState()
    {
        var parameters = new PlatformLandingZoneParameters
        {
            RegionType = "multi",
            FireWallType = "azurefirewall",
            NetworkArchitecture = "hubspoke",
            IdentitySubscriptionId = "identity",
            ManagementSubscriptionId = "management",
            ConnectivitySubscriptionId = "connectivity",
            Regions = "eastus,westus",
            EnvironmentName = "prod",
            VersionControlSystem = "local",
            OrganizationName = "contoso"
        };

        var json = JsonSerializer.Serialize(parameters, AzureMigrateJsonContext.Default.PlatformLandingZoneParameters);
        using var document = JsonDocument.Parse(json);
        var expected = new Dictionary<string, string>
        {
            ["regionType"] = "multi",
            ["fireWallType"] = "azurefirewall",
            ["networkArchitecture"] = "hubspoke",
            ["identitySubscriptionId"] = "identity",
            ["managementSubscriptionId"] = "management",
            ["connectivitySubscriptionId"] = "connectivity",
            ["regions"] = "eastus,westus",
            ["environmentName"] = "prod",
            ["versionControlSystem"] = "local",
            ["organizationName"] = "contoso"
        };
        Assert.Equal(expected.Count, document.RootElement.EnumerateObject().Count());
        foreach (var (name, value) in expected)
        {
            Assert.Equal(value, document.RootElement.GetProperty(name).GetString());
        }

        var restored = JsonSerializer.Deserialize(json, AzureMigrateJsonContext.Default.PlatformLandingZoneParameters);
        Assert.NotNull(restored);
        Assert.Equal(parameters with { CachedAt = restored.CachedAt }, restored);
        Assert.True(restored.IsComplete);
        Assert.Equal("{}", JsonSerializer.Serialize(new PlatformLandingZoneParameters(),
            AzureMigrateJsonContext.Default.PlatformLandingZoneParameters));
    }
}
