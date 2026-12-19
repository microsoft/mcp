// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Core.Tests.Areas.Server.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Commands.Runtime;
using Microsoft.Mcp.Core.Areas.Server.Commands.ServerInstructions;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands;

public class ServiceCollectionExtensionsTests
{
    [Theory]
    [InlineData(TransportTypes.StdIo)]
    [InlineData(TransportTypes.Http)]
    public async Task AddAzureMcpServer_CodexSessionTelemetry_RoundTripsRequestMetadata(string configuredTransport)
    {
        var services = SetupBaseServices();
        services.AddSingleton<IServerInstructionsProvider, NullServerInstructionsProvider>();
        services.AddAzureMcpServer(new ServerStartOptions { Transport = configuredTransport, DisableProxyTools = true });
        var loader = Substitute.For<IToolLoader>();
        loader.CallToolHandler(Arg.Any<RequestContext<CallToolRequestParams>>(), Arg.Any<CancellationToken>())
            .Returns(new CallToolResult { Content = [new TextContentBlock { Text = "Result" }] });
        services.AddSingleton(loader);
        services.AddSingleton<ITelemetryService, TelemetryService>();
        var information = Substitute.For<IMachineInformationProvider>();
        information.GetMacAddressHash().Returns(Task.FromResult("synthetic-hash"));
        information.GetOrCreateDeviceId().Returns(Task.FromResult<string?>("synthetic-device"));
        services.AddSingleton(information);
        await using var provider = services.BuildServiceProvider();
        var configuration = provider.GetRequiredService<IOptions<McpServerConfiguration>>().Value;
        configuration.Name = $"session-telemetry-{configuredTransport}";
        var completed = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == configuration.Name,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => completed.Enqueue(activity)
        };
        ActivitySource.AddActivityListener(listener);
        await provider.GetRequiredService<ITelemetryService>().InitializeAsync();
        var options = provider.GetRequiredService<IOptions<McpServerOptions>>().Value;
        await using var transport = new CustomTestTransport();
        await using var server = McpServer.Create(transport, options);
        var responses = new ConcurrentDictionary<string, TaskCompletionSource<JsonRpcMessageWithId>>();
        transport.MessageListener = message =>
        {
            if (message is JsonRpcMessageWithId response &&
                message is JsonRpcResponse or JsonRpcError &&
                responses.TryGetValue(response.Id.ToString(), out var completion))
            {
                completion.TrySetResult(response);
            }
        };
        var runTask = server.RunAsync(TestContext.Current.CancellationToken);
        try
        {
            foreach (var sessionId in new string?[] { "first-session", "second-session", null })
            {
                var requestId = sessionId ?? "missing-session";
                var responseCompletion = new TaskCompletionSource<JsonRpcMessageWithId>(TaskCreationOptions.RunContinuationsAsynchronously);
                responses[requestId] = responseCompletion;
                await transport.SendMessageAsync(new JsonRpcRequest
                {
                    Id = new RequestId(requestId),
                    Method = RequestMethods.ToolsCall,
                    Params = new JsonObject
                    {
                        ["name"] = "test-tool",
                        ["_meta"] = new JsonObject
                        {
                            ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
                            ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject(),
                            ["io.modelcontextprotocol/clientInfo"] = new JsonObject { ["name"] = "codex-mcp-client", ["version"] = "1.0" },
                            ["sessionId"] = sessionId
                        }
                    },
                    Context = new JsonRpcMessageContext { ProtocolVersion = "2026-07-28" }
                }, TestContext.Current.CancellationToken);

                var response = await responseCompletion.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                var result = Assert.IsType<JsonRpcResponse>(response).Result;
                Assert.Equal("Result", result!["content"]![0]!["text"]!.GetValue<string>());
                Assert.True(completed.TryDequeue(out var activity));
                Assert.Equal("codex-mcp-client", activity.GetTagItem(TagName.ClientName));
                Assert.Equal(sessionId, activity.GetTagItem(TagName.SessionId));
                if (configuredTransport == TransportTypes.Http)
                {
                    Assert.Null(activity.GetTagItem(TagName.CopilotSessionId));
                    Assert.Null(activity.GetTagItem(TagName.ClaudeCodeSessionId));
                }
            }
        }
        finally
        {
            await transport.DisposeAsync();
            await runTask;
        }
    }

    [Fact]
    public async Task AddAzureMcpServer_DiscoveryThenLegacyInitialize_Succeeds()
    {
        var services = SetupBaseServices();
        services.AddSingleton<IServerInstructionsProvider, NullServerInstructionsProvider>();
        services.AddAzureMcpServer(new ServerStartOptions { Transport = TransportTypes.StdIo });
        services.AddSingleton(Substitute.For<IToolLoader>());
        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<McpServerOptions>>().Value;

        await using var transport = new CustomTestTransport();
        await using var server = McpServer.Create(transport, options);
        var responses = new Dictionary<string, TaskCompletionSource<JsonRpcMessageWithId>>
        {
            ["discover"] = new(TaskCreationOptions.RunContinuationsAsynchronously),
            ["initialize"] = new(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        transport.MessageListener = message =>
        {
            if (message is JsonRpcMessageWithId response
                && message is JsonRpcResponse or JsonRpcError
                && responses.TryGetValue(response.Id.ToString(), out var completion))
            {
                completion.TrySetResult(response);
            }
        };
        var runTask = server.RunAsync(TestContext.Current.CancellationToken);
        try
        {
            await transport.SendMessageAsync(new JsonRpcRequest
            {
                Id = new RequestId("discover"),
                Method = RequestMethods.ServerDiscover,
                Params = new JsonObject
                {
                    ["_meta"] = new JsonObject
                    {
                        ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
                        ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject()
                    }
                }
            }, TestContext.Current.CancellationToken);

            var discovery = await responses["discover"].Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.IsType<JsonRpcResponse>(discovery);

            await transport.SendMessageAsync(new JsonRpcRequest
            {
                Id = new RequestId("initialize"),
                Method = RequestMethods.Initialize,
                Params = new JsonObject
                {
                    ["protocolVersion"] = "2025-11-25",
                    ["capabilities"] = new JsonObject(),
                    ["clientInfo"] = new JsonObject { ["name"] = "test-client", ["version"] = "1.0" }
                }
            }, TestContext.Current.CancellationToken);

            var initialization = await responses["initialize"].Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            if (initialization is JsonRpcError error)
            {
                Assert.Fail($"Initialize after discovery failed: {error.Error.Message}");
            }
            var response = Assert.IsType<JsonRpcResponse>(initialization);
            Assert.Equal("2025-11-25", response.Result!["protocolVersion"]!.GetValue<string>());
        }
        finally
        {
            await transport.DisposeAsync();
            await runTask;
        }
    }

    [Theory]
    [InlineData("2025-11-25", false, "annotated", false)]
    [InlineData("2026-07-28", true, "annotated", false)]
    [InlineData("2025-11-25", false, "nested", false)]
    [InlineData("2026-07-28", true, "icon", false)]
    [InlineData("2026-07-28", false, "plain", false)]
    [InlineData("2025-11-25", false, "annotated", true)]
    [InlineData("2026-07-28", true, "annotated", true)]
    [InlineData("2025-11-25", false, "nested", true)]
    [InlineData("2026-07-28", true, "icon", true)]
    [InlineData("2026-07-28", false, "plain", true)]
    public async Task AddAzureMcpServer_ExternalResult_RoundTrips(string protocolVersion, bool isError, string contentKind, bool useRelativeNames)
    {
        using var structuredContent = JsonDocument.Parse("""{"value":42}""");
#pragma warning disable MCP9005 // Exercise nested sampling content.
        ContentBlock content = contentKind switch
        {
            "annotated" => new TextContentBlock { Text = "Result", Annotations = new Annotations { Priority = 0.5f } },
            "nested" => new ToolResultContentBlock
            {
                ToolUseId = "tool-use",
                Content = [new TextContentBlock { Text = "Result", Annotations = new Annotations { Priority = 0.5f } }]
            },
            "icon" => new ResourceLinkBlock
            {
                Name = "resource",
                Uri = "https://example.test/resource",
                Icons = [new Icon { Source = "https://example.test/icon.png" }]
            },
            _ => new TextContentBlock { Text = "Result" }
        };
#pragma warning restore MCP9005
        var client = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test tool", () => new CallToolResult
            {
                Content = [content],
                StructuredContent = structuredContent.RootElement.Clone(),
                Meta = new JsonObject { ["source"] = "external" },
                IsError = isError
            });
        var discovery = new MockMcpDiscoveryStrategyBuilder().AddServer("test-server", client).Build();
        await using var loader = new RegistryToolLoader(
            discovery,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
            Substitute.For<ILogger<RegistryToolLoader>>());

        var services = SetupBaseServices(useRelativeNames);
        services.AddSingleton<IServerInstructionsProvider, NullServerInstructionsProvider>();
        services.AddAzureMcpServer(new ServerStartOptions { Transport = TransportTypes.StdIo });
        services.AddSingleton<IToolLoader>(loader);
        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<McpServerOptions>>().Value;

        await using var transport = new CustomTestTransport();
        await using var server = McpServer.Create(transport, options);
        var received = new TaskCompletionSource<JsonRpcMessageWithId>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.MessageListener = message =>
        {
            if (message is JsonRpcMessageWithId response
                && message is JsonRpcResponse or JsonRpcError
                && response.Id.ToString() == "test")
            {
                received.TrySetResult(response);
            }
        };
        var runTask = server.RunAsync(TestContext.Current.CancellationToken);
        await transport.SendMessageAsync(new JsonRpcRequest
        {
            Id = new RequestId("test"),
            Method = RequestMethods.ToolsCall,
            Params = new JsonObject
            {
                ["name"] = "test-tool",
                ["arguments"] = new JsonObject(),
                ["_meta"] = protocolVersion == "2026-07-28"
                    ? new JsonObject
                    {
                        ["io.modelcontextprotocol/protocolVersion"] = protocolVersion,
                        ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject()
                    }
                    : null
            },
            Context = new JsonRpcMessageContext { ProtocolVersion = protocolVersion }
        }, TestContext.Current.CancellationToken);

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (message is JsonRpcError error)
        {
            Assert.Fail($"MCP request failed: {error.Error.Message}");
        }
        var response = Assert.IsType<JsonRpcResponse>(message);
        var result = Assert.IsType<JsonObject>(response.Result);
        var resultContent = result["content"]![0]!;
        if (contentKind == "icon")
        {
            Assert.Equal("https://example.test/icon.png", resultContent["icons"]![0]!["src"]!.GetValue<string>());
        }
        else
        {
            var text = contentKind == "nested" ? resultContent["content"]![0]! : resultContent;
            Assert.Equal("Result", text["text"]!.GetValue<string>());
            if (contentKind != "plain")
            {
                Assert.Equal(0.5f, text["annotations"]!["priority"]!.GetValue<float>());
            }
        }
        Assert.Equal(42, result["structuredContent"]!["value"]!.GetValue<int>());
        Assert.Equal("external", result["_meta"]!["source"]!.GetValue<string>());
        Assert.Equal(isError, result["isError"]!.GetValue<bool>());
        Assert.Equal(protocolVersion == "2026-07-28" ? "complete" : null, result["resultType"]?.GetValue<string>());

        await transport.DisposeAsync();
        await runTask;
    }

    private IServiceCollection SetupBaseServices(bool useRelativeNames = false)
    {
        var services = CommandFactoryHelpers.SetupCommonServices();
        services.AddSingleton(sp => CommandFactoryHelpers.CreateCommandFactory(sp));
        services.AddSingleIdentityTokenCredentialProvider();
        services.AddSingleton<Microsoft.Mcp.Core.Areas.Server.Models.IRegistryRoot>(RegistryDiscoveryStrategyHelper.CreateRegistry());

        var serverConfiguration = new McpServerConfiguration
        {
            Name = "Azure.Mcp.Server",
            ShortName = "azure",
            DisplayName = "Azure MCP Server",
            Version = "1.0.0",
            RootCommandGroupName = "azmcp",
            Description = "Test description",
            UseRelativeNamespaceCommandNames = useRelativeNames
        };
        services.AddSingleton(serverConfiguration);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(serverConfiguration));

        return services;
    }

    [Theory]
    [InlineData(true, "webapp_get")]
    [InlineData(false, "appservice_webapp_get")]
    public async Task AddAzureMcpServer_AppliesServerNamespaceNamingPolicy(bool useRelativeNames, string expectedName)
    {
        var services = SetupBaseServices(useRelativeNames);
        services.AddAzureMcpServer(new ServerStartOptions { Mode = "namespace", DisableProxyTools = true });
        await using var provider = services.BuildServiceProvider();
        var loader = provider.GetRequiredService<NamespaceToolLoader>();
        var request = McpTestUtilities.CreateToolCallRequest("appservice");

        Assert.Contains(loader.GetChildToolList(request, "appservice"), tool => tool.Name == expectedName);
    }

    [Fact]
    public void AddAzureMcpServer_RegistersCommonServices()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        // Verify common services are registered
        var provider = services.BuildServiceProvider();

        // Verify base discovery strategies
        Assert.NotNull(provider.GetService<RegistryDiscoveryStrategy>());

        // Verify base tool loaders
        Assert.NotNull(provider.GetService<CommandFactoryToolLoader>());

        // Verify runtime
        Assert.NotNull(provider.GetService<IMcpRuntime>());
        Assert.IsType<McpRuntime>(provider.GetService<IMcpRuntime>());
    }

    [Fact]
    public void AddAzureMcpServer_WithSingleProxy_RegistersSingleProxyToolLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Mode = "single"
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the correct tool loader is registered
        Assert.NotNull(provider.GetService<IToolLoader>());
        Assert.IsType<SingleProxyToolLoader>(provider.GetService<IToolLoader>());

        // Verify discovery strategy is registered
        Assert.NotNull(provider.GetService<IMcpDiscoveryStrategy>());
        Assert.IsType<RegistryDiscoveryStrategy>(provider.GetService<IMcpDiscoveryStrategy>());
    }

    [Fact]
    public void AddAzureMcpServer_WithNamespaceProxy_RegistersCompositeToolLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Mode = "namespace"
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the correct tool loader is registered
        // In namespace mode, we now use CompositeToolLoader that includes NamespaceToolLoader
        Assert.NotNull(provider.GetService<IToolLoader>());
        var compositeToolLoader = Assert.IsType<CompositeToolLoader>(provider.GetService<IToolLoader>());

        // Verify CompositeToolLoader contains ServerToolLoader
        // In namespace mode, we use ServerToolLoader for external MCP servers
        Assert.Contains(compositeToolLoader._toolLoaders, tl => tl is ServerToolLoader);
    }

    [Fact]
    public void AddAzureMcpServer_WithDefaultMode_RegistersServerToolLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            // No mode specified - should use default "namespace" mode
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the correct tool loader is registered
        Assert.NotNull(provider.GetService<IToolLoader>());
        var compositeToolLoader = Assert.IsType<CompositeToolLoader>(provider.GetService<IToolLoader>());

        // Verify CompositeToolLoader contains ServerToolLoader
        // Current default mode is namespace mode, it uses ServerToolLoader for external MCP servers
        Assert.Contains(compositeToolLoader._toolLoaders, tl => tl is ServerToolLoader);
    }

    [Fact]
    public void AddAzureMcpServer_WithStdioTransport_ConfiguresStdioTransport()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            // Define proxy as "single" to prevent CompositeDiscoveryStrategy error
            Mode = "single"
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        // Build the provider to verify that service registration succeeded without exceptions
        var provider = services.BuildServiceProvider();

        // Check that appropriate registration was completed
        Assert.NotNull(provider.GetService<IMcpRuntime>());

        // Verify that the service collection contains an McpServer registration
        Assert.Contains(services, sd => sd.ServiceType == typeof(McpServer));
    }

    [Fact]
    public void AddAzureMcpServer_ConfiguresMcpServerOptions()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
        };

        services.AddSingleton<IServerInstructionsProvider, NullServerInstructionsProvider>();

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();
        var mcpServerOptions = provider.GetService<IOptions<McpServerOptions>>()?.Value;

        // Verify server options are configured
        Assert.NotNull(mcpServerOptions);
        Assert.Null(mcpServerOptions.ProtocolVersion);
        Assert.NotNull(mcpServerOptions.ServerInfo);
        Assert.NotNull(mcpServerOptions.Handlers);
        Assert.NotNull(mcpServerOptions.Handlers.ListToolsHandler);
        Assert.NotNull(mcpServerOptions.Handlers.CallToolHandler);
    }

    [Fact]
    public void AddAzureMcpServer_RegistersOptionsWithSameInstance()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            ReadOnly = true
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();
        var registeredOptions = provider.GetService<ServerRuntimeConfiguration>();
        var wrappedOptions = provider.GetService<IOptions<ServerRuntimeConfiguration>>()?.Value;

        // Verify both registrations point to the same instance
        Assert.NotNull(registeredOptions);
        Assert.NotNull(wrappedOptions);
        Assert.Same(registeredOptions, wrappedOptions);
        Assert.True(registeredOptions.ReadOnly);
    }

    [Fact]
    public void AddAzureMcpServer_WithReadOnlyOption_RegistersOption()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            ReadOnly = true
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();
        var registeredOptions = provider.GetService<ServerRuntimeConfiguration>();

        Assert.NotNull(registeredOptions);
        Assert.True(registeredOptions.ReadOnly);

        // Verify the option is also available as IOptions<ServerRuntimeConfiguration>
        var optionsMonitor = provider.GetService<IOptions<ServerRuntimeConfiguration>>();
        Assert.NotNull(optionsMonitor);
        Assert.True(optionsMonitor.Value.ReadOnly);
    }

    [Fact]
    public void AddAzureMcpServer_WithSpecificServiceAreas_RegistersCompositeToolLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Namespace = ["keyvault", "storage"]
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the correct tool loader is registered
        Assert.NotNull(provider.GetService<IToolLoader>());
        Assert.IsType<CompositeToolLoader>(provider.GetService<IToolLoader>());

        // Verify the presence of CommandFactoryToolLoader which is used for service areas
        Assert.NotNull(provider.GetService<CommandFactoryToolLoader>());

        // Verify runtime
        Assert.NotNull(provider.GetService<IMcpRuntime>());
        Assert.IsType<McpRuntime>(provider.GetService<IMcpRuntime>());
    }

    [Theory]
    [InlineData("keyvault")]
    [InlineData("storage")]
    [InlineData("servicebus")]
    public void AddAzureMcpServer_WithSingleServiceArea_RegistersAppropriateServices(string serviceArea)
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Namespace = [serviceArea]
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the tool loader is registered correctly
        Assert.NotNull(provider.GetService<IToolLoader>());
        Assert.IsType<CompositeToolLoader>(provider.GetService<IToolLoader>());

        // Verify runtime
        Assert.NotNull(provider.GetService<IMcpRuntime>());
        Assert.IsType<McpRuntime>(provider.GetService<IMcpRuntime>());
    }

    [Fact]
    public void AddAzureMcpServer_WithInvalidProxyMode_UsesDefaultLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Mode = "invalid-mode"
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        Assert.Null(provider.GetService<IToolLoader>());
        Assert.Null(provider.GetService<IMcpDiscoveryStrategy>());
    }

    [Fact]
    public void AddAzureMcpServer_WithNullProxy_UsesDefaultLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Mode = null
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        Assert.Null(provider.GetService<IToolLoader>());
        Assert.Null(provider.GetService<IMcpDiscoveryStrategy>());
    }

    [Fact]
    public void AddAzureMcpServer_WithAllMode_RegistersCompositeToolLoader()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo,
            Mode = "all"
        };

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();

        // Verify the correct tool loader is registered (CompositeToolLoader for all tools mode)
        Assert.NotNull(provider.GetService<IToolLoader>());
        Assert.IsType<CompositeToolLoader>(provider.GetService<IToolLoader>());

        // Verify discovery strategy is registered for individual tools
        Assert.NotNull(provider.GetService<IMcpDiscoveryStrategy>());
        Assert.IsType<RegistryDiscoveryStrategy>(provider.GetService<IMcpDiscoveryStrategy>());
    }

    [Fact]
    public void AddAzureMcpServer_WithNullProvider_ConfiguresNullServerInstructions()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo
        };

        services.AddSingleton<IServerInstructionsProvider, NullServerInstructionsProvider>();

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();
        var mcpServerOptions = provider.GetService<IOptions<McpServerOptions>>()?.Value;

        // Verify server instructions are configured
        Assert.NotNull(mcpServerOptions);
        Assert.Null(mcpServerOptions.ServerInstructions);
    }

    [Fact]
    public void AddAzureMcpServer_WithProvider_ConfiguresServerInstructions()
    {
        // Arrange
        var services = SetupBaseServices();
        var options = new ServerStartOptions
        {
            Transport = TransportTypes.StdIo
        };

        var instructionsProvider = Substitute.For<IServerInstructionsProvider>();
        instructionsProvider.GetServerInstructions().Returns("Server specific instructions here\nThese instructions are specific to each server");
        services.AddSingleton(instructionsProvider);

        // Act
        services.AddAzureMcpServer(options);

        // Assert
        var provider = services.BuildServiceProvider();
        var mcpServerOptions = provider.GetService<IOptions<McpServerOptions>>()?.Value;

        // Verify server instructions are configured
        Assert.NotNull(mcpServerOptions);
        Assert.NotNull(mcpServerOptions.ServerInstructions);
        Assert.NotEmpty(mcpServerOptions.ServerInstructions);

        // Output the actual content for debugging
        var instructions = mcpServerOptions.ServerInstructions;

        // Verify the instructions contain expected sections
        Assert.Contains("Server specific instructions here", instructions);
        Assert.Contains("These instructions are specific to each server", instructions);
    }
}
