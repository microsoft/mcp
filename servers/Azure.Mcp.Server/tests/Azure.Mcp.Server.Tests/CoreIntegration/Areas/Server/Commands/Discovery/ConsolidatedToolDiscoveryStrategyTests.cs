// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands.Discovery;

public class ConsolidatedToolDiscoveryStrategyTests
{
    private static ConsolidatedToolDiscoveryStrategy CreateStrategy(
        ServerRuntimeConfiguration? configuration = null,
        ICommandFactory? commandFactory = null)
    {
        ICommandFactory factory = commandFactory ?? CommandFactoryHelpers.CreateCommandFactory();
        var serviceProvider = CommandFactoryHelpers.SetupCommonServices().BuildServiceProvider();
        var runtimeConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());
        var configurationOptions = Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            Name = "Test Server",
            ShortName = "test",
            Version = "Test Version",
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        });

        var logger = Substitute.For<ILogger<ConsolidatedToolDiscoveryStrategy>>();
        var providerLogger = Substitute.For<ILogger<ResourceConsolidatedToolDefinitionProvider>>();
        var serverAssembly = typeof(Mcp.Server.Program).Assembly;

        ResourceConsolidatedToolDefinitionProvider definitionProvider = new(providerLogger, serverAssembly, "consolidated-tools.json");

        return new ConsolidatedToolDiscoveryStrategy(factory, serviceProvider, definitionProvider, runtimeConfiguration, configurationOptions, logger);
    }

    [Fact]
    public async Task DiscoverServersAsync_ReturnsEmptyList()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var result = await strategy.DiscoverServersAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void CreateConsolidatedCommandFactory_WithDefaultOptions_ReturnsCommandFactory()
    {
        // Arrange
        var strategy = CreateStrategy();

        // Act
        var factory = strategy.CreateConsolidatedCommandFactory();

        // Assert
        Assert.NotNull(factory);
        Assert.True(factory.AllCommands.Count > 10);
    }

    [Fact]
    public void CreateConsolidatedCommandFactory_PreservesOriginalRegistrations()
    {
        ICommandFactory original = CommandFactoryHelpers.CreateCommandFactory();
        ConsolidatedToolDiscoveryStrategy strategy = CreateStrategy(commandFactory: original);
        ICommandFactory consolidated = strategy.CreateConsolidatedCommandFactory();

        Assert.NotEmpty(consolidated.AllCommands);
        foreach ((string routingName, CommandRegistration registration) in consolidated.AllCommands)
        {
            string displayedArea = Assert.IsType<string>(consolidated.GetServiceArea(routingName));
            string originalName = routingName[(displayedArea.Length + 1)..];
            Assert.Same(original.FindCommandRegistration(originalName), registration);
            Assert.Equal(original.GetServiceArea(originalName), registration.ToolNamespaceName);
        }
    }

    [Fact]
    public void CreateConsolidatedCommandFactory_WithNamespaceFilter_FiltersCommands()
    {
        // Arrange
        var configuration = new ServerRuntimeConfiguration { Namespace = ["storage"] };
        var strategy = CreateStrategy(configuration: configuration);

        // Act
        var factory = strategy.CreateConsolidatedCommandFactory();

        // Assert
        Assert.NotNull(factory);
        // Should only have storage-related consolidated commands
        Assert.InRange(factory.AllCommands.Count, 1, 9);
    }

    [Fact]
    public void CreateConsolidatedCommandFactory_WithReadOnlyFilter_FiltersCommands()
    {
        // Arrange
        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };
        var strategy = CreateStrategy(configuration: configuration);

        // Act
        var factory = strategy.CreateConsolidatedCommandFactory();

        // Assert
        Assert.NotNull(factory);
        var allCommands = factory.AllCommands;
        Assert.NotEmpty(allCommands);
        // All commands should be read-only
        Assert.All(allCommands.Values, registration => Assert.True(registration.Command.Metadata.ReadOnly));
    }

    [Fact]
    public void CreateConsolidatedCommandFactory_HandlesEmptyNamespaceFilter()
    {
        // Arrange
        var configuration = new ServerRuntimeConfiguration { Namespace = [] };
        var strategy = CreateStrategy(configuration: configuration);

        // Act
        var factory = strategy.CreateConsolidatedCommandFactory();

        // Assert
        Assert.NotNull(factory);
        Assert.NotEmpty(factory.AllCommands);
    }
}
