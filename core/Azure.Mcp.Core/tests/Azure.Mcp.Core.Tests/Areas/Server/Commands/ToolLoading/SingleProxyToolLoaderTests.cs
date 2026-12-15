// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Core.Tests.Areas.Server.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands.ToolLoading;

public class SingleProxyToolLoaderTests
{
    [Fact]
    public async Task CallToolHandler_WithAnnotatedExternalResult_PreservesContent()
    {
        var client = new MockMcpClientBuilder()
            .AddTool("account_get", "Get account", () => new CallToolResult
            {
                Content = [new TextContentBlock { Text = "Result", Annotations = new Annotations { Priority = 0.5f } }],
                IsError = false
            });
        await using var loader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration(), client, "storage");

        var result = await loader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand("storage", "account_get"), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("Result", content.Text);
        Assert.Equal(0.5f, Assert.IsType<Annotations>(content.Annotations).Priority);
    }

    private static Microsoft.Extensions.Options.IOptions<McpServerConfiguration> CreateServerConfigurationOptions()
    {
        return Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            Name = "Azure.Mcp.Server",
            ShortName = "azure",
            DisplayName = "Azure MCP Server",
            Version = "1.0.0",
            RootCommandGroupName = "azmcp",
            Description = "This server/tool provides real-time, programmatic access to all Azure products, services, and resources."
        });
    }

    private static RegistryDiscoveryStrategy CreateStrategy(ServerRuntimeConfiguration configuration, ILogger<RegistryDiscoveryStrategy> logger)
    {
        var serverConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        var registryRoot = RegistryDiscoveryStrategyHelper.CreateRegistry();
        return new RegistryDiscoveryStrategy(serverConfiguration, logger, httpClientFactory, registryRoot!);
    }

    private static (SingleProxyToolLoader toolLoader, ICommandFactory commandFactory, IMcpDiscoveryStrategy discoveryStrategy) CreateToolLoader(
        bool useRealDiscovery = true,
        ServerRuntimeConfiguration? configuration = null)
    {
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var logger = Substitute.For<ILogger<SingleProxyToolLoader>>();
        var runtimeConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());
        var serverConfiguration = CreateServerConfigurationOptions();

        if (useRealDiscovery)
        {
            var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
            var registryLogger = Substitute.For<ILogger<RegistryDiscoveryStrategy>>();
            var registryDiscoveryStrategy = CreateStrategy(runtimeConfiguration.Value, registryLogger);
            var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, runtimeConfiguration, serverConfiguration, registryDiscoveryStrategy);
            return (toolLoader, commandFactory, registryDiscoveryStrategy);
        }
        else
        {
            var mockCommandFactory = Substitute.For<ICommandFactory>();
            var mockDiscoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
            var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(), mockCommandFactory, logger, runtimeConfiguration, serverConfiguration, mockDiscoveryStrategy);
            return (toolLoader, mockCommandFactory, mockDiscoveryStrategy);
        }
    }

    [Fact]
    public async Task ListToolsHandler_ReturnsAzureToolWithExpectedSchema()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotEmpty(result.Tools);

        var azureTool = result.Tools.FirstOrDefault(t => t.Name == "azure");
        Assert.NotNull(azureTool);
        Assert.NotNull(azureTool.Description);
        Assert.NotEmpty(azureTool.Description!);
        // Verify the tool has proper structure
        Assert.True(azureTool.InputSchema.ValueKind != JsonValueKind.Undefined);
        Assert.False(azureTool.OutputSchema.HasValue);
        Assert.NotNull(azureTool.Annotations);
    }

    [Theory]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task ListToolsHandler_StructuredOutputModeEmitsSingleAggregateSchema(
        StructuredOutputMode mode)
    {
        var (toolLoader, _, mockDiscoveryStrategy) = CreateToolLoader(
            useRealDiscovery: false,
            new ServerRuntimeConfiguration { StructuredOutputMode = mode });
        mockDiscoveryStrategy.DiscoverServersAsync(TestContext.Current.CancellationToken)
            .Returns(Task.FromResult(Enumerable.Empty<IMcpServerProvider>()));

        var result = await toolLoader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(),
            TestContext.Current.CancellationToken);

        var tool = Assert.Single(result.Tools);
        Assert.True(tool.OutputSchema.HasValue);
        var variants = tool.OutputSchema.Value.GetProperty("oneOf");
        Assert.Equal(3, variants.GetArrayLength());
        var required = variants[1].GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString());
        Assert.Contains("tool", required);
        Assert.Contains("command", required);
        Assert.Contains("result", required);
        Assert.Equal(
            "object",
            variants[1].GetProperty("properties").GetProperty("result").GetProperty("type").GetString());
    }

    [Fact]
    public async Task ListToolsHandler_WithMockedDiscovery_ReturnsSingleAzureTool()
    {
        // Arrange
        var (toolLoader, commandFactory, mockDiscoveryStrategy) = CreateToolLoader(useRealDiscovery: false);
        var request = McpTestUtilities.CreateToolListRequest();

        // Setup mock to return empty servers (SingleProxyToolLoader always returns the azure tool)
        mockDiscoveryStrategy.DiscoverServersAsync(TestContext.Current.CancellationToken)
            .Returns([]);

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result.Tools);

        var azureTool = result.Tools.First();
        Assert.Equal("azure", azureTool.Name);
    }

    [Fact]
    public async Task CallToolHandler_WithLearnMode_ReturnsRootToolsList()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var arguments = new Dictionary<string, object?>
        {
            ["learn"] = true,
            ["intent"] = "List available tools"
        };
        var request = McpTestUtilities.CreateToolCallRequest("azure", arguments);

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.IsError);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);

        // Should contain information about available tools
        var textContent = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textContent);
        Assert.NotEmpty(textContent.Text);
    }

    [Theory]
    [InlineData(StructuredOutputMode.Duplicated, false)]
    [InlineData(StructuredOutputMode.Compact, true)]
    public async Task CallToolHandler_LearnReturnsAggregateToolList(
        StructuredOutputMode mode,
        bool expectsCompactContent)
    {
        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { StructuredOutputMode = mode },
            new MockMcpClientBuilder(),
            "registry-server");
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["learn"] = true,
            ["intent"] = "List available tools"
        });

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.False(result.IsError ?? false);
        Assert.True(result.StructuredContent.HasValue);
        Assert.Equal("tool-list", result.StructuredContent.Value.GetProperty("kind").GetString());
        Assert.Equal("registry-server", result.StructuredContent.Value.GetProperty("tools")[0].GetProperty("tool").GetString());
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        var toolsJson = result.StructuredContent.Value.GetProperty("tools").GetRawText();
        Assert.Equal(
            expectsCompactContent
                ? StructuredOutputHelper.CompactContentMessage
                : $"""
                  Here are the available tools.
                  Next, identify the tool you want to learn about and run again with the "learn" argument and the "tool" name to get a list of available commands and their parameters.

                  {toolsJson}
                  """,
            text);
    }

    [Theory]
    [InlineData("storage", true)]
    [InlineData("registry-server", false)]
    public async Task CallToolHandler_WithNamespaceFilter_OnlyLearnsEnabledDiscoveredServers(string serverName, bool shouldBeListed)
    {
        await using var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { Namespace = ["storage"], StructuredOutputMode = StructuredOutputMode.Compact },
            new MockMcpClientBuilder(),
            serverName);
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?> { ["learn"] = true });

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.True(result.StructuredContent.HasValue);
        var tools = result.StructuredContent.Value.GetProperty("tools");
        Assert.Equal(shouldBeListed, tools.EnumerateArray().Any(tool => tool.GetProperty("tool").GetString() == serverName));
    }

    [Theory]
    [InlineData("extension", false)]
    [InlineData("server", false)]
    [InlineData("tools", false)]
    [InlineData("subscription", false)]
    [InlineData("group", false)]
    [InlineData("extension", true)]
    public async Task CallToolHandler_WithIgnoredGroupName_AllowsDiscoveredServer(string serverName, bool filterNamespace)
    {
        var executions = 0;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("account_list", "List accounts", () =>
            {
                executions++;
                return new CallToolResult { Content = [], IsError = false };
            });
        await using var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration
            {
                Namespace = filterNamespace ? [serverName] : null,
                StructuredOutputMode = StructuredOutputMode.Compact
            }, clientBuilder, serverName, includeIgnoredLocalGroup: true);

        var rootResult = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?> { ["learn"] = true }),
            TestContext.Current.CancellationToken);
        Assert.True(rootResult.StructuredContent.HasValue);
        Assert.Equal(serverName, Assert.Single(rootResult.StructuredContent.Value.GetProperty("tools").EnumerateArray()).GetProperty("tool").GetString());

        using var activity = new Activity("test-activity").Start();
        var learnResult = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
            {
                ["tool"] = serverName,
                ["learn"] = true
            }),
            TestContext.Current.CancellationToken);
        Assert.True(learnResult.StructuredContent.HasValue);
        Assert.Contains("account_list", learnResult.StructuredContent.Value.GetRawText());
        activity.AssertTagEquals(TagName.ToolArea, serverName);

        var result = await toolLoader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand(serverName, "account_list"),
            TestContext.Current.CancellationToken);
        Assert.False(result.IsError ?? false);
        Assert.Equal(1, executions);
        activity.AssertTagEquals(TagName.ToolArea, serverName);
    }

    [Fact]
    public async Task CallToolHandler_WithUppercaseDiscoveredServer_LearnsCanonicalArea()
    {
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("account_list", "List storage accounts", () => new CallToolResult { Content = [], IsError = false });
        await using var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { Namespace = ["registry-server"] }, clientBuilder, "registry-server");
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["tool"] = "REGISTRY-SERVER",
            ["learn"] = true
        });
        using var activity = new Activity("test-activity").Start();

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.False(result.IsError ?? false);
        activity.AssertTagEquals(TagName.ToolArea, "registry-server");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CallToolHandler_WithUnknownTool_RecordsUnknownIdentity(bool learn)
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var arguments = new Dictionary<string, object?>
        {
            ["learn"] = learn,
            ["tool"] = "user@example.com",
            ["command"] = "user@example.com",
            ["intent"] = "Learn about nonexistent tool"
        };
        var request = McpTestUtilities.CreateToolCallRequest("azure", arguments);
        using var activity = new Activity("test-activity").Start();

        // Act & Assert
        // The current implementation throws KeyNotFoundException for unknown tools
        await Assert.ThrowsAsync<KeyNotFoundException>(async () =>
            await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken));
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    public async Task CallToolHandler_WithDisabledNamespace_DoesNotLearnOrExecute(bool learn, bool warmCache, bool supportsSampling)
    {
        var command = Substitute.For<IBaseCommand>();
        command.Id.Returns("keyvault_secret_list");
        command.Metadata.Returns(new ToolMetadata { ReadOnly = true, Destructive = false });
        command.GetCommand().Returns(new Command("secret_list", "List secrets"));
        command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = System.Net.HttpStatusCode.OK });

        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azure", "Azure Server");
        rootGroup.AddSubGroup(new CommandGroup("storage", "Storage tools"));
        rootGroup.AddSubGroup(new CommandGroup("keyvault", "Key Vault tools"));
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.GroupCommands(Arg.Is<string[]>(groups => groups.Length == 1 && groups[0] == "keyvault"))
            .Returns(new Dictionary<string, CommandRegistration> { ["secret_list"] = new CommandRegistration(command, null) });
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration> { ["secret_list"] = new CommandRegistration(command, null) });
        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        discoveryStrategy.DiscoverServersAsync(Arg.Any<CancellationToken>()).Returns([]);
        var configuration = new ServerRuntimeConfiguration();
        await using var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(configuration),
            CreateServerConfigurationOptions(),
            discoveryStrategy);
        if (warmCache)
        {
            await toolLoader.CallToolHandler(McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
            {
                ["tool"] = "keyvault",
                ["learn"] = true
            }), TestContext.Current.CancellationToken);
            commandFactory.ClearReceivedCalls();
        }
        configuration.Namespace = ["storage"];

        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["intent"] = "List secrets",
            ["tool"] = "keyvault",
            ["command"] = "secret_list",
            ["learn"] = learn
        });
        var server = BaseToolLoaderTests.CreateSamplingServer(supportsSampling, "keyvault");
        request = McpTestUtilities.CreateToolCallRequest(request.Params!, server);
        using var activity = new Activity("test-activity").Start();

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains("storage", text);
        Assert.DoesNotContain("keyvault", text);
        commandFactory.DidNotReceive().GroupCommands(Arg.Any<string[]>());
        await command.DidNotReceive().ExecuteAsync(
            Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>());
        await discoveryStrategy.DidNotReceive().GetOrCreateClientAsync(
            Arg.Any<string>(), Arg.Any<McpClientOptions?>(), Arg.Any<CancellationToken>());
        await server.Received(supportsSampling ? 1 : 0).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(rpc => BaseToolLoaderTests.IsUserSamplingRequest(rpc)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CallToolHandler_ToolLearnModeWithIntent_SendsUserRoleSamplingRequest()
    {
        var listTool = new Tool
        {
            Name = "account_list",
            Description = "List storage accounts",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(listTool, _ => new CallToolResult
            {
                Content = [new TextContentBlock { Text = "Listed accounts" }],
                IsError = false
            });
        await using var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration(), clientBuilder, "registry-server");
        var server = BaseToolLoaderTests.CreateSamplingServer(
            true, """{"command":"account_list","parameters":{}}""");
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["tool"] = "registry-server",
            ["learn"] = true,
            ["intent"] = "List storage accounts"
        });
        request = McpTestUtilities.CreateToolCallRequest(request.Params!, server);

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.NotEqual(true, result.IsError);
        Assert.Equal("Listed accounts", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        await server.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(rpc => BaseToolLoaderTests.IsUserSamplingRequest(rpc)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CallToolHandler_WithIntentOnly_AutoEnablesLearnMode()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var arguments = new Dictionary<string, object?>
        {
            ["intent"] = "Show me available Azure tools"
            // Intent only, should trigger learn mode automatically based on the implementation
        };
        var request = McpTestUtilities.CreateToolCallRequest("azure", arguments);

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.IsError);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);

        // Should return learn mode information since intent was provided without tool/command
        var textContent = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textContent);
        Assert.NotEmpty(textContent.Text);
        // The actual behavior shows available tools list
        Assert.Contains("Here are the available tools", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithMissingToolAndCommand_ReturnsGuidanceMessage()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);

        // No learn, tool, or command parameters - should get guidance message
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>());

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.IsError); // This is guidance, not an error
        Assert.NotNull(result.Content);
        Assert.Single(result.Content);

        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Contains("tool\" and \"command\" parameters are required", textContent.Text);
        Assert.Contains("Run again with the \"learn\" argument", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithNullParams_ReturnsGuidanceMessage()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var request = McpTestUtilities.CreateToolCallRequest((CallToolRequestParams)null!, Substitute.For<McpServer>());

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.IsError);
        Assert.NotNull(result.Content);
        Assert.Single(result.Content);

        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Contains("tool\" and \"command\" parameters are required", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithLearnRequestForCommandFactoryManagedTool_UsesCommandFactory()
    {
        // Arrange
        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azmcp", "Azure MCP");
        rootGroup.SubGroup.Add(new CommandGroup("storage", "Storage commands"));
        commandFactory.RootGroup.Returns(rootGroup);

        var command = Substitute.For<IBaseCommand>();
        command.Id.Returns("storage_account_list");
        command.Metadata.Returns(new ToolMetadata { ReadOnly = true, Destructive = false });
        command.GetCommand().Returns(new Command("account_list", "List storage accounts"));
        commandFactory.GroupCommands(Arg.Is<string[]>(groups => groups.Length == 1 && groups[0] == "storage"))
            .Returns(new Dictionary<string, CommandRegistration> { ["account_list"] = new CommandRegistration(command, null) });

        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Namespace = ["storage"] }),
            CreateServerConfigurationOptions(),
            discoveryStrategy);
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["intent"] = "List storage commands",
            ["tool"] = "STORAGE",
            ["learn"] = true
        });
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        var textContent = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Contains("account_list", textContent.Text);
        activity.AssertTagDoesNotExist(TagName.ToolName);
        activity.AssertTagEquals(TagName.ToolArea, "storage");
        commandFactory.Received(1).GroupCommands(Arg.Is<string[]>(groups => groups.Length == 1 && groups[0] == "storage"));
        await discoveryStrategy.DidNotReceive().GetOrCreateClientAsync(
            Arg.Any<string>(), Arg.Any<McpClientOptions?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("account_list")]
    [InlineData("ACCOUNT_LIST")]
    public async Task CallToolHandler_WithExecutionRequestForCommandFactoryManagedTool_ExecutesCommand(string commandName)
    {
        // Arrange
        var command = Substitute.For<IBaseCommand>();
        command.Id.Returns("storage_account_list");
        command.Metadata.Returns(new ToolMetadata { ReadOnly = true, Destructive = false });
        command.GetCommand().Returns(new Command("account_list", "List storage accounts"));
        command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse
            {
                Status = System.Net.HttpStatusCode.OK,
                Message = "Managed command executed"
            });

        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azure", "Azure Server");
        rootGroup.AddSubGroup(new CommandGroup("storage", "Storage tools"));
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.GroupCommands(Arg.Is<string[]>(groups => groups.Length == 1 && groups[0] == "storage"))
            .Returns(new Dictionary<string, CommandRegistration> { ["account_list"] = new CommandRegistration(command, null) });
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration> { ["account_list"] = new CommandRegistration(command, null) });
        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Namespace = ["storage"] }),
            CreateServerConfigurationOptions(),
            discoveryStrategy);
        var request = CreateCallToolRequestWithToolAndCommand("STORAGE", commandName);
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsError ?? false);
        var textContent = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Contains("Managed command executed", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, "account_list");
        activity.AssertTagEquals(TagName.ToolArea, "storage");
        await command.Received(1).ExecuteAsync(
            Arg.Is<CommandContext>(context => context.McpServer == request.Server),
            Arg.Any<ParseResult>(),
            TestContext.Current.CancellationToken);
        await discoveryStrategy.DidNotReceive().GetOrCreateClientAsync(
            Arg.Any<string>(), Arg.Any<McpClientOptions?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CallToolHandler_WithLocalCommandMcpContent_AppendsNativeBlocks()
    {
        var embedded = new EmbeddedResourceBlock
        {
            Resource = new TextResourceContents
            {
                Uri = "file:///tmp/report.md",
                MimeType = "text/markdown",
                Text = "# Report"
            }
        };
        var link = new ResourceLinkBlock
        {
            Uri = "file:///tmp/report.md",
            Name = "report.md"
        };
        var command = Substitute.For<IBaseCommand>();
        command.Id.Returns("storage_account_list");
        command.Metadata.Returns(new ToolMetadata { ReadOnly = true, Destructive = false });
        command.GetCommand().Returns(new Command("account_list", "List storage accounts"));
        command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse
            {
                Status = System.Net.HttpStatusCode.OK,
                Message = "Managed command executed",
                McpContent = [embedded, link]
            });

        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azure", "Azure Server");
        rootGroup.AddSubGroup(new CommandGroup("storage", "Storage tools"));
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.GroupCommands(Arg.Is<string[]>(groups => groups.SequenceEqual(new[] { "storage" })))
            .Returns(new Dictionary<string, CommandRegistration> { ["account_list"] = new CommandRegistration(command, null) });
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration> { ["account_list"] = new CommandRegistration(command, null) });
        var toolLoader = new SingleProxyToolLoader(
            new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Namespace = ["storage"] }),
            CreateServerConfigurationOptions(),
            Substitute.For<IMcpDiscoveryStrategy>());

        CallToolResult result = await toolLoader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand("storage", "account_list"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError ?? false);
        Assert.IsType<TextContentBlock>(result.Content[0]);
        Assert.Same(embedded, result.Content[1]);
        Assert.Same(link, result.Content[2]);
    }

    [Fact]
    public async Task CallToolHandler_CompactGuidanceReturnsAggregateMessage()
    {
        var (toolLoader, _, _) = CreateToolLoader(
            useRealDiscovery: false,
            new ServerRuntimeConfiguration { StructuredOutputMode = StructuredOutputMode.Compact });

        var result = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("azure"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError ?? false);
        Assert.Equal(
            StructuredOutputHelper.CompactContentMessage,
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        Assert.True(result.StructuredContent.HasValue);
        Assert.Equal("message", result.StructuredContent.Value.GetProperty("kind").GetString());
        Assert.Contains(
            "required",
            result.StructuredContent.Value.GetProperty("message").GetString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(StructuredOutputMode.Duplicated, false)]
    [InlineData(StructuredOutputMode.Compact, true)]
    public async Task CallToolHandler_ChildResultUsesSingleAggregateEnvelope(
        StructuredOutputMode mode,
        bool expectsCompactContent)
    {
        using var document = JsonDocument.Parse("""{"value":42}""");
        var downstreamResult = new CallToolResult
        {
            Content = [new TextContentBlock { Text = "Listed accounts" }],
            StructuredContent = document.RootElement.Clone(),
            IsError = false
        };
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("account_list", "List storage accounts", () => downstreamResult);
        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { StructuredOutputMode = mode },
            clientBuilder,
            "registry-server");

        var result = await toolLoader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand("registry-server", "account_list"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError ?? false);
        Assert.True(result.StructuredContent.HasValue);
        var structuredContent = result.StructuredContent.Value;
        Assert.Equal("tool-result", structuredContent.GetProperty("kind").GetString());
        Assert.Equal("registry-server", structuredContent.GetProperty("tool").GetString());
        Assert.Equal("account_list", structuredContent.GetProperty("command").GetString());
        var proxiedResult = structuredContent.GetProperty("result");
        Assert.Equal(
            "Listed accounts",
            proxiedResult.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(
            42,
            proxiedResult.GetProperty("structuredContent").GetProperty("value").GetInt32());
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Equal(
            expectsCompactContent ? StructuredOutputHelper.CompactContentMessage : "Listed accounts",
            text);
    }

    [Fact]
    public async Task CallToolHandler_CompactChildErrorOmitsStructuredContent()
    {
        var clientBuilder = new MockMcpClientBuilder()
            .AddErrorTool("account_list", "List storage accounts", "Invalid request.");
        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { StructuredOutputMode = StructuredOutputMode.Compact },
            clientBuilder,
            "registry-server");

        var result = await toolLoader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand("registry-server", "account_list"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.False(result.StructuredContent.HasValue);
        Assert.Equal(
            "Invalid request.",
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Fact]
    public async Task CallToolHandler_ClientExceptionReturnsErrorResult()
    {
        var client = LoopbackMcpClient.Create(_ => throw new InvalidOperationException("Transport failed."));
        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        discoveryStrategy.GetOrCreateClientAsync(
                "storage",
                Arg.Any<McpClientOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(client);
        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azmcp", "Azure MCP");
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration>());
        var loader = new SingleProxyToolLoader(new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
            CreateServerConfigurationOptions(),
            discoveryStrategy);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => loader.CallToolHandler(
            CreateCallToolRequestWithToolAndCommand("storage", "account_list"),
            TestContext.Current.CancellationToken).AsTask());

        Assert.Contains("Transport failed.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetChildToolList_WithReadOnlyOption_ReturnsOnlyReadOnlyTools()
    {
        // Arrange
        var toolsResult = new JsonObject([
            new("tools", new JsonArray([
                new JsonObject([
                    new("name", "storage"),
                    new("inputSchema", new JsonObject { ["type"] = "object" }),
                    new("annotations", new JsonObject([
                        new("readOnlyHint", true)
                    ]))
                ]),
                new JsonObject([
                    new("name", "keyvault"),
                    new("inputSchema", new JsonObject { ["type"] = "object" }),
                    new("annotations", new JsonObject([
                        new("readOnlyHint", false)
                    ]))
                ])
            ]))
        ]);
        var mcpClient = LoopbackMcpClient.Create(req =>
            req.Method == RequestMethods.ToolsList
                ? new JsonRpcResponse { Result = toolsResult }
                : null);
        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azmcp", "Azure MCP");
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration>());
        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        discoveryStrategy.GetOrCreateClientAsync("storage", Arg.Any<McpClientOptions?>(), TestContext.Current.CancellationToken)
            .Returns(mcpClient);
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration() { ReadOnly = true });
        var logger = Substitute.For<ILogger<SingleProxyToolLoader>>();

        var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, configuration, CreateServerConfigurationOptions(), discoveryStrategy);
        var request = McpTestUtilities.CreateToolCallRequest("storage");

        // Act
        var tools = await toolLoader.GetToolsInGroupAsync(request, "storage", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(tools);
        Assert.All(tools, tool => Assert.True(tool.Annotations?.ReadOnlyHint, $"Tool '{tool.Name}' should have ReadOnlyHint = true when ReadOnly mode is enabled"));
    }

    [Fact]
    public async Task GetChildToolList_WithIsHttpOption_DoesNotReturnLocalRequiredTools()
    {
        // Arrange
        var toolsResult = new JsonObject([
            new("tools", new JsonArray([
                new JsonObject([
                    new("name", "storage"),
                    new("inputSchema", new JsonObject { ["type"] = "object" }),
                    new("meta", new JsonObject([
                        new(McpHelper.LocalRequiredHintMetaKey, true)
                    ]))
                ]),
                new JsonObject([
                    new("name", "keyvault"),
                    new("inputSchema", new JsonObject { ["type"] = "object" }),
                    new("meta", new JsonObject([
                        new(McpHelper.LocalRequiredHintMetaKey, false)
                    ]))
                ])
            ]))
        ]);
        var mcpClient = LoopbackMcpClient.Create(req =>
            req.Method == RequestMethods.ToolsList
                ? new JsonRpcResponse { Result = toolsResult }
                : null);
        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azmcp", "Azure MCP");
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration>());
        var discoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        discoveryStrategy.GetOrCreateClientAsync("storage", Arg.Any<McpClientOptions?>(), TestContext.Current.CancellationToken)
            .Returns(mcpClient);
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration() { Transport = TransportTypes.Http });
        var logger = Substitute.For<ILogger<SingleProxyToolLoader>>();

        var toolLoader = new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, configuration, CreateServerConfigurationOptions(), discoveryStrategy);
        var request = McpTestUtilities.CreateToolCallRequest("storage");

        // Act
        var tools = await toolLoader.GetToolsInGroupAsync(request, "storage", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(tools);
        Assert.All(tools, tool =>
        {
            Assert.False(McpHelper.HasHint(tool, McpHelper.LocalRequiredHintMetaKey),
                $"Tool '{tool.Name}' should have LocalRequiredHint = false when HTTP mode is enabled");
        });
    }

    [Fact]
    public async Task CallToolHandler_AfterRemoteTimeToLiveExpires_RefreshesLearnedCommands()
    {
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("old-tool", "Old tool", "Old result")
            .WithTimeToLive(TimeSpan.Zero);
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("storage", clientBuilder)
            .Build();
        var commandFactory = Substitute.For<ICommandFactory>();
        commandFactory.RootGroup.Returns(new CommandGroup("azmcp", "Azure MCP"));
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration>());
        var toolLoader = new SingleProxyToolLoader(
            new CommandContextAccessor(),
            commandFactory,
            Substitute.For<ILogger<SingleProxyToolLoader>>(),
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
            CreateServerConfigurationOptions(),
            discoveryStrategy);
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
        {
            ["learn"] = true,
            ["tool"] = "storage"
        });

        var initial = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);
        clientBuilder.RemoveTool("old-tool").AddTool("new-tool", "New tool", "New result");
        var refreshed = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.Contains("old-tool", Assert.Single(initial.Content.OfType<TextContentBlock>()).Text);
        var refreshedText = Assert.Single(refreshed.Content.OfType<TextContentBlock>()).Text;
        Assert.Contains("new-tool", refreshedText);
        Assert.DoesNotContain("old-tool", refreshedText);
    }

    [Fact]
    public async Task SingleProxyToolLoader_CachesRootToolsJson()
    {
        // Arrange
        var (toolLoader, _, _) = CreateToolLoader(useRealDiscovery: true);
        var arguments = new Dictionary<string, object?>
        {
            ["learn"] = true
        };
        var request = McpTestUtilities.CreateToolCallRequest("azure", arguments);

        // Act - Call twice to test caching
        var result1 = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);
        var result2 = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Both calls should succeed and return consistent results
        Assert.NotNull(result1);
        Assert.NotNull(result2);
        Assert.Null(result1.IsError);
        Assert.Null(result2.IsError);

        // Content should be consistent (testing that caching works)
        var content1 = result1.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
        var content2 = result2.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
        Assert.NotNull(content1);
        Assert.NotNull(content2);
        Assert.Equal(content1, content2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task CallToolHandler_ConcurrentRootLearning_PublishesOneSnapshot(StructuredOutputMode? mode)
    {
        var (toolLoader, factory, discovery) = CreateToolLoader(
            useRealDiscovery: false, new ServerRuntimeConfiguration { StructuredOutputMode = mode });
        factory.RootGroup.Returns(new CommandGroup("root", "Root command group"));
        var firstDiscovery = new TaskCompletionSource<IEnumerable<IMcpServerProvider>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondDiscovery = new TaskCompletionSource<IEnumerable<IMcpServerProvider>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var discoveries = 0;
        discovery.DiscoverServersAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            Interlocked.Increment(ref discoveries) == 1 ? firstDiscovery.Task : secondDiscovery.Task);
        var firstProvider = Substitute.For<IMcpServerProvider>();
        firstProvider.CreateMetadata().Returns(new McpServerMetadata("first", "first", "First snapshot"));
        var secondProvider = Substitute.For<IMcpServerProvider>();
        secondProvider.CreateMetadata().Returns(new McpServerMetadata("second", "second", "Second snapshot"));
        var firstRequest = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?> { ["learn"] = true });
        var secondRequest = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?> { ["learn"] = true });

        var firstCall = toolLoader.CallToolHandler(firstRequest, TestContext.Current.CancellationToken).AsTask();
        var secondCall = toolLoader.CallToolHandler(secondRequest, TestContext.Current.CancellationToken).AsTask();
        firstDiscovery.SetResult([firstProvider]);
        var firstResult = await firstCall;
        secondDiscovery.SetResult([secondProvider]);
        var secondResult = await secondCall;
        var cachedResult = await toolLoader.CallToolHandler(firstRequest, TestContext.Current.CancellationToken);

        var firstText = Assert.IsType<TextContentBlock>(Assert.Single(firstResult.Content)).Text;
        var firstPayload = firstResult.StructuredContent?.GetRawText() ?? firstText;
        Assert.Contains("first", firstPayload);
        Assert.DoesNotContain("second", firstPayload);
        Assert.Equal(firstText, Assert.IsType<TextContentBlock>(Assert.Single(secondResult.Content)).Text);
        Assert.Equal(firstText, Assert.IsType<TextContentBlock>(Assert.Single(cachedResult.Content)).Text);
        Assert.Equal(firstResult.StructuredContent?.GetRawText(), secondResult.StructuredContent?.GetRawText());
        Assert.Equal(2, discoveries);
    }

    [Fact]
    public async Task CallToolHandler_RootDiscoveryFailure_AllowsRetry()
    {
        var (toolLoader, factory, discovery) = CreateToolLoader(useRealDiscovery: false);
        factory.RootGroup.Returns(new CommandGroup("root", "Root command group"));
        var attempts = 0;
        var failure = new InvalidOperationException("Discovery failed.");
        discovery.DiscoverServersAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            Interlocked.Increment(ref attempts) == 1
                ? Task.FromException<IEnumerable<IMcpServerProvider>>(failure)
                : Task.FromResult<IEnumerable<IMcpServerProvider>>([]));
        var request = McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?> { ["learn"] = true });

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken).AsTask()));

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);
        Assert.NotEmpty(result.Content);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void SingleProxyToolLoader_Constructor_ThrowsOnNullArguments()
    {
        // Arrange
        var commandFactory = Substitute.For<ICommandFactory>();
        ;
        var logger = Substitute.For<ILogger<SingleProxyToolLoader>>();
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration());
        var serverConfigurationOptions = CreateServerConfigurationOptions();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new SingleProxyToolLoader(new CommandContextAccessor(), null!, logger, configuration, serverConfigurationOptions));
        Assert.Throws<ArgumentNullException>(() => new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, null!, configuration, serverConfigurationOptions));
        Assert.Throws<ArgumentNullException>(() => new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, null!, serverConfigurationOptions));
        Assert.Throws<ArgumentNullException>(() => new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, configuration, null!));
    }

    #region Execution-Time Mode Enforcement Tests

    private static SingleProxyToolLoader CreateToolLoaderWithMockClient(
        ServerRuntimeConfiguration configuration,
        MockMcpClientBuilder clientBuilder,
        string serverName,
        bool includeIgnoredLocalGroup = false)
    {
        var commandFactory = Substitute.For<ICommandFactory>();
        var rootGroup = new CommandGroup("azmcp", "Azure MCP");
        if (includeIgnoredLocalGroup)
        {
            rootGroup.AddSubGroup(new CommandGroup(serverName, "Ignored local group"));
        }
        commandFactory.RootGroup.Returns(rootGroup);
        commandFactory.AllCommands.Returns(new Dictionary<string, CommandRegistration>());
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer(serverName, serverName, $"{serverName} description", clientBuilder)
            .Build();

        var logger = Substitute.For<ILogger<SingleProxyToolLoader>>();
        var runtimeConfiguration = Microsoft.Extensions.Options.Options.Create(configuration);

        return new SingleProxyToolLoader(new CommandContextAccessor(), commandFactory, logger, runtimeConfiguration, CreateServerConfigurationOptions(), discoveryStrategy);
    }

    private static RequestContext<CallToolRequestParams> CreateCallToolRequestWithToolAndCommand(
        string tool, string command)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["intent"] = $"Execute {command}",
            ["tool"] = tool,
            ["command"] = command,
        };

        return McpTestUtilities.CreateToolCallRequest("azure", arguments);
    }

    [Theory]
    [InlineData("account_list")]
    [InlineData("ACCOUNT_LIST")]
    public async Task CallToolHandler_WithRemoteCommand_ExecutesCanonicalName(string commandName)
    {
        var executions = 0;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("account_list", "List storage accounts", () =>
            {
                executions++;
                return new CallToolResult { Content = [], IsError = false };
            });
        await using var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration
        {
            Namespace = ["storage"],
            StructuredOutputMode = StructuredOutputMode.Duplicated
        }, clientBuilder, "storage");
        var request = CreateCallToolRequestWithToolAndCommand("STORAGE", commandName);
        using var activity = new Activity("test-activity").Start();

        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Equal(1, executions);
        activity.AssertTagEquals(TagName.ToolName, "account_list");
        activity.AssertTagEquals(TagName.ToolArea, "storage");
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        Assert.True(result.StructuredContent.HasValue);
        Assert.Equal("account_list", result.StructuredContent.Value.GetProperty("command").GetString());
    }

    [Theory]
    [InlineData("account_create")]
    [InlineData("user@example.com")]
    public async Task CallToolHandler_WithReadOnlyMode_RejectsNonReadOnlyCommand(string commandName)
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "account_list",
            Description = "List storage accounts",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var writeTool = new Tool
        {
            Name = "account_create",
            Description = "Create storage account",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var writeToolExecuted = false;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Listed accounts" }] })
            .AddTool(writeTool, _ =>
            {
                writeToolExecuted = true;
                return new CallToolResult { Content = [new TextContentBlock { Text = "Created account" }] };
            });

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration { ReadOnly = true }, clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", commandName);
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(writeToolExecuted, "Non-read-only tool should not be executed in read-only mode");
        Assert.Null(result.IsError); // No error should happen. Instead learning should be called.
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Contains("Here are the available commands and their input schema", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, "registry-server");
    }

    [Fact]
    public async Task CallToolHandler_WithReadOnlyMode_AllowsReadOnlyCommand()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "account_list",
            Description = "List storage accounts",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Listed accounts" }] });

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration { ReadOnly = true }, clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "account_list");
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsError ?? false);
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Equal("Listed accounts", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, "account_list");
        activity.AssertTagEquals(TagName.ToolArea, "registry-server");
    }

    [Fact]
    public async Task CallToolHandler_WithHttpMode_RejectsLocalRequiredCommand()
    {
        // Arrange
        var localTool = new Tool
        {
            Name = "local_command",
            Description = "Local-only command",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations(),
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, true)]
        };

        var remoteTool = new Tool
        {
            Name = "remote_command",
            Description = "Remote-safe command",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations()
        };

        var localToolExecuted = false;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(localTool, _ =>
            {
                localToolExecuted = true;
                return new CallToolResult { Content = [new TextContentBlock { Text = "Local result" }] };
            })
            .AddTool(remoteTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Remote result" }] });

        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { Transport = TransportTypes.Http },
            clientBuilder,
            "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "local_command");
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(localToolExecuted, "Local-required tool should not be executed in HTTP mode");
        Assert.Null(result.IsError); // No error should happen. Instead learning should be called.
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Contains("Here are the available commands and their input schema", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, "registry-server");
    }

    [Fact]
    public async Task CallToolHandler_WithHttpMode_AllowsNonLocalRequiredCommand()
    {
        // Arrange
        var remoteTool = new Tool
        {
            Name = "remote_command",
            Description = "Remote-safe command",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations()
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(remoteTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Remote result" }] });

        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { Transport = TransportTypes.Http },
            clientBuilder,
            "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "remote_command");

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsError ?? false);
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Equal("Remote result", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithReadOnlyMode_RejectsCommandWithNullAnnotations()
    {
        // Arrange — tool without annotations should be rejected in read-only mode
        var toolWithoutAnnotations = new Tool
        {
            Name = "unknown_command",
            Description = "Tool without annotations",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = null
        };

        var toolExecuted = false;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(toolWithoutAnnotations, _ =>
            {
                toolExecuted = true;
                return new CallToolResult { Content = [new TextContentBlock { Text = "Result" }] };
            });

        var toolLoader = CreateToolLoaderWithMockClient(
            new ServerRuntimeConfiguration { ReadOnly = true },
            clientBuilder,
            "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "unknown_command");

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(toolExecuted, "Tool without ReadOnlyHint should not be executed in read-only mode");
        Assert.Null(result.IsError); // No error should happen. Instead learning should be called.
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Contains("Here are the available tools", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithoutModeRestrictions_AllowsNonReadOnlyCommand()
    {
        // Arrange
        var writeTool = new Tool
        {
            Name = "account_create",
            Description = "Create storage account",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(writeTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Created account" }] });

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration(), clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "account_create");

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert — should execute without restrictions
        Assert.False(result.IsError ?? false);
        var textContent = result.Content.OfType<TextContentBlock>().First();
        Assert.Equal("Created account", textContent.Text);
        Assert.False(result.StructuredContent.HasValue);
    }

    #endregion

    #region Telemetry tests

    [Fact]
    public async Task SingleToolLoader_HasSingleToolParameters_WhenToolDoesNotGetCalled()
    {
        // Arrange
        var clientBuilder = new MockMcpClientBuilder();

        using var activity = new Activity("test-activity");
        activity.Start();

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration { ReadOnly = true }, clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "account_list");
        request.Params.Arguments?.Add("learn", JsonDocument.Parse("true").RootElement);

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);
        activity.AssertTagEquals(TagName.ToolParameters, toolParameters =>
        {
            var parametersList = JsonSerializer.Deserialize(toolParameters.ToString()!, ModelsJsonContext.Default.ListString);
            Assert.NotNull(parametersList);
            Assert.Equal(4, parametersList.Count);
            Assert.Contains("intent", parametersList);
            Assert.Contains("command", parametersList);
            Assert.Contains("tool", parametersList);
            Assert.Contains("learn", parametersList);
        });
    }

    [Fact]
    public async Task SingleToolLoader_HasNoToolParameters_WhenToolCallHasNoParameters()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "account_list",
            Description = "List storage accounts",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Listed accounts" }] });

        using var activity = new Activity("test-activity");
        activity.Start();

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration { ReadOnly = true }, clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "account_list");

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        activity.AssertTagDoesNotExist(TagName.ToolParameters);
    }

    [Fact]
    public async Task SingleToolLoader_CollectsToolParameters_WhenToolCallHasParameters()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "account_list",
            Description = "List storage accounts",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Listed accounts" }] });

        using var activity = new Activity("test-activity");
        activity.Start();

        var toolLoader = CreateToolLoaderWithMockClient(new ServerRuntimeConfiguration { ReadOnly = true }, clientBuilder, "registry-server");

        var request = CreateCallToolRequestWithToolAndCommand("registry-server", "account_list");
        request.Params.Arguments?.Add("parameters", JsonDocument.Parse("""{"subscription": "test-sub"}""").RootElement);

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);
        activity.AssertTagEquals(TagName.ToolParameters, toolParameters =>
        {
            var parametersList = JsonSerializer.Deserialize(toolParameters.ToString()!, ModelsJsonContext.Default.ListString);
            Assert.NotNull(parametersList);
            Assert.Single(parametersList);
            Assert.Contains("subscription", parametersList);
        });
    }

    #endregion
}
