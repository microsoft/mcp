// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Redis.Services;
using Azure.ResourceManager;
using Azure.ResourceManager.Redis.Models;
using Azure.ResourceManager.Resources;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Redis.Tests;

public class RedisServiceTests
{
    private static RedisService CreateService(IAzureService azureService) =>
        new(azureService, Substitute.For<ILogger<RedisService>>());

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task CreateResourceAsync_PreservesDeploymentRequestJson(bool enabled, bool includeModules)
    {
        const string subscription = "11111111-1111-1111-1111-111111111111";
        using var handler = new RedisDeploymentHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        using var transport = new HttpClientTransport(httpClient);
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        var client = new ArmClient(credential, subscription, new ArmClientOptions { Transport = transport });
        var azureService = Substitute.For<IAzureService>();
        azureService.GetSubscription(subscription, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(client.GetSubscriptionResource(SubscriptionResource.CreateResourceIdentifier(subscription)));

        var resource = await CreateService(azureService).CreateResourceAsync(
            subscription, "rg1", "cache1", "eastus", null, enabled, enabled,
            includeModules ? ["RedisJSON"] : null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Creating", resource.Status);
        Assert.Equal(2, handler.RequestCount);
        Assert.NotNull(handler.DeploymentBody);
        using var document = JsonDocument.Parse(handler.DeploymentBody);
        var properties = document.RootElement.GetProperty("properties");
        Assert.Equal("Incremental", properties.GetProperty("mode").GetString());
        var parameters = properties.GetProperty("parameters");
        var setting = enabled ? "Enabled" : "Disabled";
        var modulesJson = includeModules ? """[{"name":"RedisJSON"}]""" : "[]";
        using var expected = JsonDocument.Parse($$"""
            {
              "resourceName": { "value": "cache1" },
              "location": { "value": "eastus" },
              "skuName": { "value": "Balanced_B0" },
              "accessKeyAuthenticationEnabled": { "value": "{{setting}}" },
              "publicNetworkAccess": { "value": "{{setting}}" },
              "modules": { "value": {{modulesJson}} }
            }
            """);
        Assert.True(JsonElement.DeepEquals(expected.RootElement, parameters), parameters.GetRawText());
    }

    [Fact]
    public async Task ListResourcesAsync_ThrowsKeyNotFoundException_WhenSubscriptionNotFound()
    {
        // Arrange - GetSubscription returning null should surface as a typed
        // not-found exception (404) rather than a plain Exception (500). See #458.
        var azureService = Substitute.For<IAzureService>();
        azureService.GetSubscription("sub123", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns((SubscriptionResource)null!);

        var service = CreateService(azureService);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.ListResourcesAsync("sub123", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateResourceAsync_ThrowsKeyNotFoundException_WhenSubscriptionNotFound()
    {
        // Arrange
        var azureService = Substitute.For<IAzureService>();
        azureService.GetSubscription("sub123", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns((SubscriptionResource)null!);

        var service = CreateService(azureService);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.CreateResourceAsync("sub123", "rg1", "cache1", "eastus", "Balanced_B0", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void MapAcrResource_WithNullRedisConfiguration_DoesNotThrow_AndYieldsNullConfigFields()
    {
        // Arrange - Basic/Standard tier caches can be created without explicit
        // configuration, in which case RedisConfiguration is null (see issue #457).
        var data = ArmRedisModelFactory.RedisData(
            id: new ResourceIdentifier("/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg1/providers/Microsoft.Cache/Redis/cache1"),
            name: "cache1",
            location: AzureLocation.EastUS,
            sku: new RedisSku(RedisSkuName.Basic, RedisSkuFamily.BasicOrStandard, 0),
            redisConfiguration: null,
            zonalAllocationPolicy: null);

        // Act - mapping must not throw when RedisConfiguration is null.
        var resource = RedisService.MapAcrResource(data, []);

        // Assert
        Assert.Equal("cache1", resource.Name);
        Assert.Equal("AzureCacheForRedis", resource.Type);
        Assert.Equal("rg1", resource.ResourceGroupName);
        Assert.Equal("11111111-1111-1111-1111-111111111111", resource.SubscriptionId);

        // All configuration-backed fields must be null when RedisConfiguration is null.
        Assert.Null(resource.AuthNotRequired);
        Assert.Null(resource.IsRdbBackupEnabled);
        Assert.Null(resource.IsAofBackupEnabled);
        Assert.Null(resource.RdbBackupFrequency);
        Assert.Null(resource.RdbBackupMaxSnapshotCount);
        Assert.Null(resource.MaxFragmentationMemoryReserved);
        Assert.Null(resource.MaxMemoryPolicy);
        Assert.Null(resource.MaxMemoryReserved);
        Assert.Null(resource.MaxMemoryDelta);
        Assert.Null(resource.MaxClients);
        Assert.Null(resource.NotifyKeyspaceEvents);
        Assert.Null(resource.PreferredDataArchiveAuthMethod);
        Assert.Null(resource.PreferredDataPersistenceAuthMethod);
        Assert.Null(resource.ZonalConfiguration);
        Assert.Null(resource.StorageSubscriptionId);
        Assert.Null(resource.IsEntraIDAuthEnabled);
    }

    [Fact]
    public void MapAcrResource_WithRedisConfiguration_MapsConfigFields()
    {
        // Arrange
        var configuration = ArmRedisModelFactory.RedisCommonConfiguration(
            maxClients: "100",
            maxMemoryPolicy: "test-policy",
            isAadEnabled: "True");

        var data = ArmRedisModelFactory.RedisData(
            id: new ResourceIdentifier("/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg1/providers/Microsoft.Cache/Redis/cache1"),
            name: "cache1",
            location: AzureLocation.EastUS,
            sku: new RedisSku(RedisSkuName.Standard, RedisSkuFamily.BasicOrStandard, 1),
            redisConfiguration: configuration,
            zonalAllocationPolicy: null);

        // Act
        var resource = RedisService.MapAcrResource(data, []);

        // Assert
        Assert.Equal(100, resource.MaxClients);
        Assert.Equal("test-policy", resource.MaxMemoryPolicy);
        Assert.True(resource.IsEntraIDAuthEnabled);
    }
}
