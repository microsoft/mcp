// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Commands.ServerInstructions;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Tests.Client.Helpers;
using Xunit;

namespace Azure.Mcp.Server.Tests.Infrastructure;

public class ServiceRegistrationTests
{
    [Fact]
    public async Task RelativeNames_AllRegisteredAzureNamespacesAreCollisionFree()
    {
        await using var provider = (ServiceProvider)CommandFactoryHelpers.CreateDefaultServiceProvider();
        var factory = CommandFactoryHelpers.CreateCommandFactory(provider);
        await using var loader = new NamespaceToolLoader(new CommandContextAccessor(), factory,
            Options.Create(new ServerRuntimeConfiguration { Mode = ModeTypes.NamespaceProxy }),
            NullLogger<NamespaceToolLoader>.Instance, useRelativeNames: true);
        var overrides = new Dictionary<string, string>
        {
            ["deploy_app_logs_get"] = "app_logs_list",
            ["managedlustre_fs_sku_get"] = "fs_sku_list",
            ["pricing_get"] = "list",
            ["iothub_device_show"] = "device_get",
            ["workbooks_show"] = "get"
        };
        var actualOverrides = factory.AllCommands
            .Where(item => item.Value.Command.NamespaceOperationName is not null)
            .Select(item => item.Key).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(overrides.Keys.Order(StringComparer.Ordinal), actualOverrides);

        foreach (var group in factory.RootGroup.SubGroup
            .Where(group => !DiscoveryConstants.IgnoredCommandGroups.Contains(group.Name, StringComparer.OrdinalIgnoreCase)))
        {
            var registrations = factory.GroupCommands([group.Name]);
            var catalog = NamespaceCommandCatalog.Create(group.Name, registrations, true);
            Assert.Equal(registrations.Count, catalog.Commands.Count);
            foreach (var (registeredName, registration) in registrations)
            {
                var route = Assert.IsType<NamespaceCommand>(catalog.Resolve(registeredName));
                Assert.Same(registration.Command, route.Registration.Command);
                Assert.Equal(registration.ToolNamespaceName, route.Registration.ToolNamespaceName);
                var expected = overrides.TryGetValue(registeredName, out var overriddenName)
                    ? overriddenName : registeredName[(group.Name.Length + 1)..];
                Assert.Equal(expected, route.Name);
            }
        }

        var request = McpTestUtilities.CreateToolCallRequest("appservice");
        Assert.Contains(loader.GetChildToolList(request, "appservice"), tool => tool.Name == "webapp_get");
        Assert.Contains(loader.GetChildToolList(request, "sql"), tool => tool.Name == "db_get");
        Assert.Contains(loader.GetChildToolList(request, "acr"), tool => tool.Name == "registry_list");
    }

    [Fact]
    public void ConfigureServices_OptsIntoRelativeNamespaceCommandNames()
    {
        var services = new ServiceCollection();
        Program.ConfigureServices(services);
        using var provider = services.BuildServiceProvider();

        Assert.True(provider.GetRequiredService<IOptions<McpServerConfiguration>>().Value.UseRelativeNamespaceCommandNames);
    }

    [Fact]
    public void ConfigureServices_ConfiguresServerInstructions()
    {
        // Arrange
        ServiceCollection services = new();

        // Act
        Program.ConfigureServices(services);

        // Assert
        ServiceProvider provider = services.BuildServiceProvider();
        IServerInstructionsProvider? instructionsProvider = provider.GetService<IServerInstructionsProvider>();

        // Verify server instructions are configured
        Assert.NotNull(instructionsProvider);

        // Output the actual content for debugging
        string? instructions = instructionsProvider?.GetServerInstructions();

        // Verify the instructions contain expected sections
        Assert.Contains("Azure MCP server usage rules:", instructions);
        Assert.Contains("Use Azure Code Gen Best Practices:", instructions);
        Assert.Contains("Use Azure AI App Code Generation Best Practices", instructions);
    }

    [Fact]
    public void ConfigureServices_WithNonServerAreaFilter_RegistersNullServerInstructionsProvider()
    {
        // Arrange
        ServiceCollection services = new();

        // Act – a non-server area filter (CLI targeted path)
        Program.ConfigureServices(services, "storage");

        // Assert – server-mode providers should be lightweight null stubs to avoid
        // loading embedded resources on every CLI invocation
        ServiceProvider provider = services.BuildServiceProvider();
        IServerInstructionsProvider? instructionsProvider = provider.GetService<IServerInstructionsProvider>();

        Assert.NotNull(instructionsProvider);
        Assert.IsType<NullServerInstructionsProvider>(instructionsProvider);
        Assert.Null(instructionsProvider.GetServerInstructions());
    }

    [Fact]
    public void ConfigureServices_WithNullAreaFilter_RegistersRealServerInstructionsProvider()
    {
        // Arrange
        ServiceCollection services = new();

        // Act – null filter = full init; real server-mode providers must be registered
        Program.ConfigureServices(services);

        // Assert
        ServiceProvider provider = services.BuildServiceProvider();
        IServerInstructionsProvider? instructionsProvider = provider.GetService<IServerInstructionsProvider>();

        Assert.NotNull(instructionsProvider);
        Assert.IsNotType<NullServerInstructionsProvider>(instructionsProvider);
        Assert.NotNull(instructionsProvider?.GetServerInstructions());
    }
}
