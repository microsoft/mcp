// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Helpers;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands.Discovery;

public class RegisteredServerDiscoveryTests()
{
    private static RegistryDiscoveryStrategy CreateStrategy() => new(
        Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
        NullLogger<RegistryDiscoveryStrategy>.Instance,
        Substitute.For<IHttpClientFactory>(),
        RegistryServerHelper.GetRegistryRoot(typeof(Program).Assembly, "Azure.Mcp.Server.Resources.registry.json")!);

    [Fact]
    public async Task DiscoverServersAsync_LoadsFromEmbeddedRegistryResource()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);

        // Assert
        // Should successfully load from the embedded registry.json resource
        Assert.NotEmpty(result);

        // Verify we get expected server(s) from the registry
        var serverIds = result.Select(p => p.CreateMetadata().Id).ToList();
        Assert.Contains("documentation", serverIds); // Known server from registry.json
    }

    [Fact]
    public async Task DiscoverServersAsync_FoundryServerIsDiscovered()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var foundryProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "foundry");

        // Assert
        Assert.NotNull(foundryProvider);

        var metadata = foundryProvider.CreateMetadata();
        Assert.Equal("foundry", metadata.Id);
        Assert.Equal("foundry", metadata.Name);
        Assert.NotEmpty(metadata.Description);

        // Verify description contains key terms
        var description = metadata.Description.ToLowerInvariant();
        Assert.Contains("foundry", description);
        Assert.Contains("mcp", description);
    }

    [Fact]
    public async Task DiscoverServersAsync_FoundryServerHasExpectedProperties()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var foundryProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "foundry");

        // Assert
        Assert.NotNull(foundryProvider);

        var metadata = foundryProvider.CreateMetadata();
        Assert.Equal("foundry", metadata.Id);
        Assert.Equal("foundry", metadata.Name);

        // Description should mention models, agents, and evaluation workflows
        var description = metadata.Description.ToLowerInvariant();
        Assert.Contains("models", description);
        Assert.Contains("agents", description);
    }

    [Fact]
    public async Task DiscoverServersAsync_ArmServerIsDiscovered()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var armProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "arm");

        // Assert
        Assert.NotNull(armProvider);

        var metadata = armProvider.CreateMetadata();
        Assert.Equal("arm", metadata.Id);
        Assert.Equal("arm", metadata.Name);
        Assert.NotEmpty(metadata.Description);

        // Verify description contains key terms
        var description = metadata.Description.ToLowerInvariant();
        Assert.Contains("azure", description);
    }

    [Fact]
    public async Task DiscoverServersAsync_ArmServerHasExpectedProperties()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var armProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "arm");

        // Assert
        Assert.NotNull(armProvider);

        var metadata = armProvider.CreateMetadata();
        Assert.Equal("arm", metadata.Id);
        Assert.Equal("arm", metadata.Name);

        // Description should mention resource graph queries and Azure resources
        var description = metadata.Description.ToLowerInvariant();
        Assert.Contains("resource graph", description);
        Assert.Contains("resources", description);
    }

    [Fact]
    public async Task DiscoverServersAsync_DashboardsServerIsDiscovered()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var dashboardsProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "dashboards");

        // Assert
        Assert.NotNull(dashboardsProvider);

        var metadata = dashboardsProvider.CreateMetadata();
        Assert.Equal("dashboards", metadata.Id);
        Assert.Equal("dashboards", metadata.Name);
        Assert.Equal("Azure Monitor dashboards with Grafana MCP", metadata.Title);
        Assert.NotEmpty(metadata.Description);
    }

    [Fact]
    public async Task DiscoverServersAsync_DashboardsServerHasExpectedProperties()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var dashboardsProvider = result.FirstOrDefault(p => p.CreateMetadata().Name == "dashboards");

        // Assert
        Assert.NotNull(dashboardsProvider);

        // Description should mention dashboards and the main query surfaces
        var description = dashboardsProvider.CreateMetadata().Description.ToLowerInvariant();
        Assert.Contains("dashboards", description);
        Assert.Contains("azure monitor", description);
        Assert.Contains("prometheus", description);
        Assert.Contains("kusto", description);
    }

    [Fact]
    public async Task DiscoverServersAsync_AllExpectedServersArePresent()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);
        var serverIds = result.Select(p => p.CreateMetadata().Id).ToList();

        // Assert
        // Verify all expected registry servers are discovered
        Assert.Contains("documentation", serverIds);
        Assert.Contains("azd", serverIds);
        Assert.Contains("foundry", serverIds);
        Assert.Contains("arm", serverIds);
        Assert.Contains("dashboards", serverIds);
    }
}
