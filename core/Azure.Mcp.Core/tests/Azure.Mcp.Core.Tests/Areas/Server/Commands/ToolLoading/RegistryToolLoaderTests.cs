// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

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
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands.ToolLoading;

public class RegistryToolLoaderTests
{
    [Fact]
    public async Task CallToolHandler_WithAnnotatedExternalResult_PreservesContent()
    {
        IReadOnlyDictionary<string, object?>? received = null;
        using var document = JsonDocument.Parse("""{"nested":[1,true,null],"number":42,"empty":null}""");
        var client = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test tool", arguments =>
            {
                received = arguments;
                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = "Result", Annotations = new Annotations { Priority = 0.5f } }],
                    IsError = true,
                    StructuredContent = document.RootElement.Clone(),
                    Meta = new JsonObject { ["source"] = "external" }
                };
            });
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", client)
            .Build();
        await using var loader = CreateToolLoader(discoveryStrategy);

        var request = new CallToolRequestParams
        {
            Name = "test-tool",
            Arguments = new Dictionary<string, JsonElement>
            {
                ["object"] = document.RootElement.Clone(),
                ["number"] = document.RootElement.GetProperty("number").Clone(),
                ["empty"] = document.RootElement.GetProperty("empty").Clone()
            }
        };
        var result = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest(request, Substitute.For<McpServer>()), TestContext.Current.CancellationToken);

        Assert.NotNull(received);
        Assert.Equal(42, received["number"]);
        Assert.Null(received["empty"]);
        Assert.Equal(JsonValueKind.Array, Assert.IsType<JsonElement>(received["object"]).GetProperty("nested").ValueKind);
        Assert.True(result.IsError);
        Assert.Equal("external", result.Meta!["source"]!.GetValue<string>());
        Assert.Equal(3, result.StructuredContent!.Value.GetProperty("nested").GetArrayLength());
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("Result", content.Text);
        Assert.Equal(0.5f, Assert.IsType<Annotations>(content.Annotations).Priority);
    }

    private static (RegistryToolLoader toolLoader, IMcpDiscoveryStrategy mockDiscoveryStrategy) CreateToolLoaderAndDiscoveryStrategy()
    {
        var mockDiscoveryStrategy = new MockMcpDiscoveryStrategyBuilder().Build();

        var toolLoader = CreateToolLoader(mockDiscoveryStrategy);
        return (toolLoader, mockDiscoveryStrategy);
    }

    private static RegistryToolLoader CreateToolLoader(
        IMcpDiscoveryStrategy discoveryStrategy,
        ServerRuntimeConfiguration? configuration = null)
    {
        var logger = Substitute.For<ILogger<RegistryToolLoader>>();
        var serverConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());

        return new RegistryToolLoader(discoveryStrategy, serverConfiguration, logger);
    }

    [Fact]
    public async Task ListToolsHandler_WithNoServers_ReturnsEmptyToolList()
    {
        // Arrange
        var (toolLoader, mockDiscoveryStrategy) = CreateToolLoaderAndDiscoveryStrategy();
        var request = McpTestUtilities.CreateToolListRequest();

        mockDiscoveryStrategy.DiscoverServersAsync(TestContext.Current.CancellationToken)
            .Returns([]);

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Empty(result.Tools);
    }

    [Fact]
    public async Task ListToolsHandler_WithMockServerProvider_ReturnsExpectedStructure()
    {
        // Arrange
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("test-tool-1", "Test Tool 1 Description", "Test response 1")
            .AddTool("test-tool-2", "Test Tool 2 Description", "Test response 2");

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == "test-tool-1");
        Assert.Contains(result.Tools, t => t.Name == "test-tool-2");
    }

    [Theory]
    [InlineData(null, "allowed_tool_extra", "allowed_tool_extra")]
    [InlineData(null, "ALLOWED_TOOL_EXTRA", "allowed_tool_extra")]
    [InlineData(null, "allowed_tool", "allowed_tool")]
    [InlineData("server_", "server_allowed_tool_extra", "server_allowed_tool_extra")]
    [InlineData("server_", "SERVER_ALLOWED_TOOL_EXTRA", "server_allowed_tool_extra")]
    [InlineData("server_", "server_allowed_tool", "server_allowed_tool")]
    [InlineData("server_", "allowed_tool", null)]
    public async Task ListToolsHandler_WithOverlappingToolNames_ReturnsOnlyExactExposedMatch(string? prefix, string configuredTool, string? expectedTool)
    {
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("allowed_tool", "Short name", "Short response")
            .AddTool("allowed_tool_extra", "Long name", "Long response");
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", clientBuilder, toolPrefix: prefix)
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy, new ServerRuntimeConfiguration { Tool = [configuredTool] });

        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        if (expectedTool == null)
        {
            Assert.Empty(result.Tools);
        }
        else
        {
            Assert.Equal(expectedTool, Assert.Single(result.Tools).Name);
        }
    }

    [Theory]
    [InlineData(null, "allowed_tool_extra", "allowed_tool", false)]
    [InlineData(null, "ALLOWED_TOOL_EXTRA", "allowed_tool", false)]
    [InlineData(null, "allowed_tool", "allowed_tool_extra", false)]
    [InlineData(null, "ALLOWED_TOOL_EXTRA", "allowed_tool_extra", true)]
    [InlineData("server_", "server_allowed_tool_extra", "server_allowed_tool", false)]
    [InlineData("server_", "server_allowed_tool", "server_allowed_tool_extra", false)]
    [InlineData("server_", "SERVER_ALLOWED_TOOL_EXTRA", "server_allowed_tool_extra", true)]
    public async Task CallToolHandler_WithOverlappingToolNames_DispatchesOnlyExactExposedMatch(string? prefix, string configuredTool, string requestedTool, bool allowed)
    {
        var executedTools = new List<string>();
        var clientBuilder = new MockMcpClientBuilder();
        foreach (var name in new[] { "allowed_tool", "allowed_tool_extra" })
        {
            clientBuilder.AddTool(name, "Test tool", () =>
            {
                executedTools.Add(name);
                return new CallToolResult { Content = [], IsError = false };
            });
        }
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", clientBuilder, toolPrefix: prefix)
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy, new ServerRuntimeConfiguration { Tool = [configuredTool] });

        var result = await toolLoader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(requestedTool), TestContext.Current.CancellationToken);

        Assert.Equal(!allowed, result.IsError);
        if (allowed)
        {
            Assert.Equal(requestedTool[(prefix?.Length ?? 0)..], Assert.Single(executedTools));
        }
        else
        {
            Assert.Contains($"Tool '{requestedTool}' is not available", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
            Assert.Empty(executedTools);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("server_")]
    public async Task ListToolsHandler_WithMultipleOverlappingToolNames_ReturnsOnlyExactExposedMatches(string? prefix)
    {
        var clientBuilder = new MockMcpClientBuilder();
        foreach (var name in new[] { "tool", "tool_a", "tool_b", "prefix_tool_a", "tool_a_extra", "prefix_tool_b" })
        {
            clientBuilder.AddTool(name, "Test tool", "Response");
        }
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", clientBuilder, toolPrefix: prefix)
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy, new ServerRuntimeConfiguration
        {
            Tool = [(prefix + "tool_a").ToUpperInvariant(), prefix + "tool_b"]
        });

        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(new[] { prefix + "tool_a", prefix + "tool_b" }, result.Tools.Select(t => t.Name).OrderBy(name => name));
    }

    [Fact]
    public async Task ListToolsHandler_WithMultipleServerTimeToLives_UsesShortest()
    {
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("first", "first", "First server", new MockMcpClientBuilder()
                .AddTool("first-tool", "First tool", "First result")
                .WithTimeToLive(TimeSpan.FromMinutes(30)))
            .AddServer("second", "second", "Second server", new MockMcpClientBuilder()
                .AddTool("second-tool", "Second tool", "Second result")
                .WithTimeToLive(TimeSpan.FromMinutes(10)))
            .AddServer("third", "third", "Third server", new MockMcpClientBuilder()
                .AddTool("third-tool", "Third tool", "Third result"))
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);
        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Tools.Count);
        Assert.Equal(TimeSpan.FromMinutes(10), result.TimeToLive);
    }

    [Fact]
    public async Task ListToolsHandler_WithPaginatedServer_UsesShortestPageTimeToLive()
    {
        var client = LoopbackMcpClient.Create(request =>
        {
            if (request.Method != RequestMethods.ToolsList)
            {
                return null;
            }

            var isSecondPage = request.Params?["cursor"]?.GetValue<string>() == "next";
            var response = new JsonObject
            {
                ["tools"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["name"] = isSecondPage ? "second-tool" : "first-tool",
                        ["inputSchema"] = new JsonObject { ["type"] = "object" }
                    }
                },
                ["ttlMs"] = isSecondPage ? 300_000 : 1_800_000
            };
            if (!isSecondPage)
            {
                response["nextCursor"] = "next";
            }

            return new JsonRpcResponse { Result = response };
        });
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", client)
            .Build();
        var toolLoader = CreateToolLoader(discoveryStrategy);

        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, tool => tool.Name == "first-tool");
        Assert.Contains(result.Tools, tool => tool.Name == "second-tool");
        Assert.Equal(TimeSpan.FromMinutes(5), result.TimeToLive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ListRemoteToolsAsync_WithMultiplePages_ReturnsToolsFromEveryPage(string? finalCursor)
    {
        var listRequestCount = 0;
        await using var client = LoopbackMcpClient.Create(request =>
        {
            if (request.Method != RequestMethods.ToolsList)
            {
                return null;
            }

            listRequestCount++;
            var cursor = request.Params?["cursor"]?.GetValue<string>();
            var response = new JsonObject
            {
                ["tools"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["name"] = cursor switch
                        {
                            "next" => "second-tool",
                            "NEXT" => "third-tool",
                            _ => "first-tool"
                        },
                        ["inputSchema"] = new JsonObject { ["type"] = "object" }
                    }
                },
                ["ttlMs"] = cursor == "next" ? 300_000 : 1_800_000
            };
            response["nextCursor"] = cursor switch
            {
                null => "next",
                "next" => "NEXT",
                _ => finalCursor
            };

            return new JsonRpcResponse { Result = response };
        });

        var result = await ToolListCache.ListRemoteToolsAsync(client, TestContext.Current.CancellationToken);

        Assert.Collection(result.Tools,
            tool => Assert.Equal("first-tool", tool.Name),
            tool => Assert.Equal("second-tool", tool.Name),
            tool => Assert.Equal("third-tool", tool.Name));
        Assert.Equal(TimeSpan.FromMinutes(5), result.TimeToLive);
        Assert.Equal(3, listRequestCount);
    }

    [Theory]
    [InlineData(new[] { "repeat", "repeat" }, true, false, true)]
    [InlineData(new[] { "repeat", "repeat" }, false, false, true)]
    [InlineData(new[] { "first", "second", "first" }, true, false, true)]
    [InlineData(new[] { "first", "second", "first" }, false, false, true)]
    [InlineData(new[] { "first", "second", "third", "second" }, true, false, true)]
    [InlineData(new[] { "repeat", "repeat" }, true, true, true)]
    [InlineData(new[] { "first", "second", "first" }, true, true, true)]
    [InlineData(new[] { "repeat", "repeat" }, true, false, false)]
    public async Task ListToolsHandler_WithRepeatedCursor_Throws(string[] nextCursors, bool includeTools, bool initializeFirst, bool includeServerInfo)
    {
        var requestedCursors = new List<string?>();
        var repeatCursors = !initializeFirst;
        await using var client = LoopbackMcpClient.Create(request =>
        {
            if (request.Method != RequestMethods.ToolsList)
            {
                return null;
            }

            requestedCursors.Add(request.Params?["cursor"]?.GetValue<string>());
            var tools = new JsonArray();
            if (includeTools)
            {
                tools.Add(new JsonObject
                {
                    ["name"] = "test-tool",
                    ["inputSchema"] = new JsonObject { ["type"] = "object" }
                });
            }

            return new JsonRpcResponse
            {
                Result = new JsonObject
                {
                    ["tools"] = tools,
                    ["nextCursor"] = repeatCursors && requestedCursors.Count <= nextCursors.Length
                        ? nextCursors[requestedCursors.Count - 1]
                        : null,
                    ["ttlMs"] = 0
                }
            };
        }, includeServerInfo);

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", client)
            .Build();
        await using var toolLoader = new CompositeToolLoader(
            [CreateToolLoader(discoveryStrategy)], Substitute.For<ILogger<CompositeToolLoader>>());

        if (initializeFirst)
        {
            var initialResult = await toolLoader.ListToolsHandler(
                McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
            Assert.Equal(includeTools ? 1 : 0, initialResult.Tools.Count);
            requestedCursors.Clear();
            repeatCursors = true;
        }

        var exception = await Assert.ThrowsAsync<ToolListPaginationException>(
            () => toolLoader.ListToolsHandler(
                McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken).AsTask());

        var serverName = includeServerInfo ? "loopback-test-server" : TagConstants.Unknown;
        Assert.Equal(
            $"The remote MCP server {serverName} returned a repeated pagination cursor while listing tools.",
            exception.Message);
        Assert.Equal(McpErrorCode.InternalError, exception.ErrorCode);
        Assert.Equal(nextCursors.Length, requestedCursors.Count);
        Assert.Null(requestedCursors[0]);
        Assert.Equal(nextCursors[..^1], requestedCursors.Skip(1));
    }

    [Theory]
    [InlineData(true, "loopback-test-server")]
    [InlineData(false, "test-server")]
    public async Task CallToolHandler_WithOptionalServerInfo_RecordsToolSource(bool includeServerInfo, string expectedServerName)
    {
        var client = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test tool", "Test result")
            .Build(includeServerInfo);
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", client)
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy);
        using var activity = new Activity("test-activity").Start();

        var result = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("test-tool"), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Equal("Test result", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        activity.AssertTagEquals(TagName.ToolSource, "external." + expectedServerName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListToolsHandler_WithOtherListingErrors_ContinuesWithHealthyServers(bool protocolError)
    {
        await using var failedClient = LoopbackMcpClient.Create(request =>
        {
            if (request.Method != RequestMethods.ToolsList)
            {
                return null;
            }

            if (protocolError)
            {
                throw new McpProtocolException("Tool listing failed.", McpErrorCode.InternalError);
            }

            throw new InvalidOperationException("Tool listing failed.");
        });
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("failed-server", "failed-server", "Failed server", failedClient)
            .AddServer("healthy-server", "healthy-server", "Healthy server",
                new MockMcpClientBuilder().AddTool("healthy-tool", "Healthy tool", "Response"))
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy);

        var result = await toolLoader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal("healthy-tool", Assert.Single(result.Tools).Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListRemoteToolsAsync_WhenCancelled_PropagatesCancellation(bool cancelBeforeListing)
    {
        using var cancellationSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var listRequestCount = 0;
        await using var client = LoopbackMcpClient.Create(request =>
        {
            if (request.Method != RequestMethods.ToolsList)
            {
                return null;
            }

            listRequestCount++;
            if (!cancelBeforeListing && listRequestCount == 2)
            {
                cancellationSource.Cancel();
            }

            return new JsonRpcResponse
            {
                Result = new JsonObject
                {
                    ["tools"] = new JsonArray(),
                    ["nextCursor"] = $"page-{listRequestCount}"
                }
            };
        });

        if (cancelBeforeListing)
        {
            await cancellationSource.CancelAsync();
        }

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ToolListCache.ListRemoteToolsAsync(client, cancellationSource.Token));

        Assert.Equal(cancellationSource.Token, exception.CancellationToken);
        Assert.Equal(cancelBeforeListing ? 0 : 2, listRequestCount);
    }

    [Fact]
    public async Task CallToolHandler_AfterRemoteTimeToLiveExpires_UsesUpdatedToolMap()
    {
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("old-tool", "Old tool", "Old result")
            .WithTimeToLive(TimeSpan.Zero);
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", clientBuilder)
            .Build();
        var toolLoader = new CompositeToolLoader(
            [CreateToolLoader(discoveryStrategy)], Substitute.For<ILogger<CompositeToolLoader>>());
        var request = McpTestUtilities.CreateToolListRequest();

        var initial = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);
        clientBuilder.RemoveTool("old-tool").AddTool("new-tool", "New tool", "New result");
        var result = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("new-tool"), TestContext.Current.CancellationToken);
        var refreshed = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        Assert.Equal("old-tool", Assert.Single(initial.Tools).Name);
        Assert.Equal("new-tool", Assert.Single(refreshed.Tools).Name);
        Assert.False(result.IsError);
        Assert.Equal("New result", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Fact]
    public async Task ListToolsHandler_WithReadOnlyOption_FiltersProperly()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "readonly-tool",
            Description = "Read-only tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var writeTool = new Tool
        {
            Name = "write-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Read-only result" }], IsError = false })
            .AddTool(writeTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Write result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When ReadOnly is enabled, only tools with ReadOnlyHint = true should be returned
        Assert.Single(result.Tools);
        var returnedTool = result.Tools.First();
        Assert.Equal("readonly-tool", returnedTool.Name);
        Assert.True(returnedTool.Annotations?.ReadOnlyHint == true, "Returned tool should have ReadOnlyHint = true");

        // Verify that the write tool was filtered out
        Assert.DoesNotContain(result.Tools, t => t.Name == "write-tool");
    }

    [Fact]
    public async Task ListToolsHandler_WithReadOnlyDisabled_ReturnsAllTools()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "readonly-tool",
            Description = "Read-only tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var writeTool = new Tool
        {
            Name = "write-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Read-only result" }], IsError = false })
            .AddTool(writeTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Write result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = false };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When ReadOnly is disabled, all tools should be returned regardless of ReadOnlyHint
        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == "readonly-tool");
        Assert.Contains(result.Tools, t => t.Name == "write-tool");

        // Verify annotations are preserved
        var readOnlyToolResult = result.Tools.First(t => t.Name == "readonly-tool");
        var writeToolResult = result.Tools.First(t => t.Name == "write-tool");
        Assert.True(readOnlyToolResult.Annotations?.ReadOnlyHint == true);
        Assert.True(writeToolResult.Annotations?.ReadOnlyHint == false);
    }

    [Fact]
    public async Task ListToolsHandler_WithIsHttpOption_FiltersProperly()
    {
        // Arrange
        var localRequiredTool = new Tool
        {
            Name = "localrequired-tool",
            Description = "Local required tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            // Simulate a tool that requires local access (not suitable for HTTP mode)
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, true)]
        };

        var notLocalRequiredTool = new Tool
        {
            Name = "not-localrequired-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, false)]
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(localRequiredTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Local required result" }], IsError = false })
            .AddTool(notLocalRequiredTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Not local required result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { Transport = TransportTypes.Http };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When IsHttpMode is enabled, only tools with LocalRequiredHint = false should be returned
        Assert.Single(result.Tools);
        var returnedTool = result.Tools.First();
        Assert.Equal(notLocalRequiredTool.Name, returnedTool.Name);
        Assert.NotNull(returnedTool.Meta);
        Assert.False(McpHelper.HasHint(returnedTool, McpHelper.LocalRequiredHintMetaKey));

        // Verify that the write tool was filtered out
        Assert.DoesNotContain(result.Tools, t => t.Name == localRequiredTool.Name);
    }

    [Fact]
    public async Task ListToolsHandler_WithIsHttpDisabled_ReturnsAllTools()
    {
        // Arrange
        var localRequiredTool = new Tool
        {
            Name = "localrequired-tool",
            Description = "Local required tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            // Simulate a tool that requires local access (not suitable for HTTP mode)
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, true)]
        };

        var notLocalRequiredTool = new Tool
        {
            Name = "not-localrequired-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, false)]
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(localRequiredTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Local required result" }], IsError = false })
            .AddTool(notLocalRequiredTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Not local required result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { Transport = TransportTypes.StdIo };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When IsHttpMode is disabled, all tools should be returned regardless of LocalRequiredHint
        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == localRequiredTool.Name);
        Assert.Contains(result.Tools, t => t.Name == notLocalRequiredTool.Name);

        // Verify annotations are preserved
        var localRequiredToolResult = result.Tools.First(t => t.Name == localRequiredTool.Name);
        var notLocalRequiredToolResult = result.Tools.First(t => t.Name == notLocalRequiredTool.Name);
        Assert.NotNull(localRequiredToolResult.Meta);
        Assert.True(McpHelper.HasHint(localRequiredToolResult, McpHelper.LocalRequiredHintMetaKey));
        Assert.NotNull(notLocalRequiredToolResult.Meta);
        Assert.False(McpHelper.HasHint(notLocalRequiredToolResult, McpHelper.LocalRequiredHintMetaKey));
    }

    [Theory]
    [InlineData("unknown-tool")]
    [InlineData("user@example.com")]
    public async Task CallToolHandler_WithUnknownTool_ReturnsErrorResult(string toolName)
    {
        // Arrange
        var (toolLoader, _) = CreateToolLoaderAndDiscoveryStrategy();
        var request = McpTestUtilities.CreateToolCallRequest(toolName);
        using var activity = new Activity("test-activity").Start();

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);

        // Verify the error message
        var textContent = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textContent);
        Assert.Contains(toolName, textContent.Text);
        Assert.Contains("was not found", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
    }

    [Theory]
    [InlineData("blocked-tool")]
    [InlineData("user@example.com")]
    public async Task CallToolHandler_WithToolFilter_RejectsToolOutsideAllowList(string toolName)
    {
        var executions = 0;
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("blocked-tool", "Blocked tool", () =>
            {
                executions++;
                return new CallToolResult { Content = [], IsError = false };
            });
        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test server", clientBuilder)
            .Build();
        await using var toolLoader = CreateToolLoader(discoveryStrategy,
            new ServerRuntimeConfiguration { Tool = ["allowed-tool"] });
        using var activity = new Activity("test-activity").Start();

        var result = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest(toolName), TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Equal(0, executions);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
    }

    [Fact]
    public async Task RegistryToolLoader_WithDifferentOptions_BehavesConsistently()
    {
        // Arrange - Test with different service options
        var defaultOptions = new ServerRuntimeConfiguration();
        var readOnlyOptions = new ServerRuntimeConfiguration { ReadOnly = true };

        // Create empty discovery strategies for both tests
        var defaultDiscoveryStrategy = new MockMcpDiscoveryStrategyBuilder().Build();
        var readOnlyDiscoveryStrategy = new MockMcpDiscoveryStrategyBuilder().Build();

        // Create tool loaders with different options
        var defaultToolLoader = CreateToolLoader(defaultDiscoveryStrategy, defaultOptions);
        var readOnlyToolLoader = CreateToolLoader(readOnlyDiscoveryStrategy, readOnlyOptions);

        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var defaultResult = await defaultToolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);
        var readOnlyResult = await readOnlyToolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert - Both should return empty but valid results
        Assert.NotNull(defaultResult);
        Assert.NotNull(defaultResult.Tools);
        Assert.Empty(defaultResult.Tools);

        Assert.NotNull(readOnlyResult);
        Assert.NotNull(readOnlyResult.Tools);
        Assert.Empty(readOnlyResult.Tools);
    }

    [Fact]
    public async Task CallToolHandler_WithoutListToolsFirst_ShouldSucceed()
    {
        // Arrange
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("microsoft_docs_search", "Search Microsoft documentation", args =>
            {
                var question = args?.GetValueOrDefault("question")?.ToString() ?? "";
                return new CallToolResult
                {
                    Content = new List<ContentBlock> { new TextContentBlock { Text = "Tool executed successfully" } },
                    IsError = false
                };
            });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);
        var request = McpTestUtilities.CreateToolCallRequest("microsoft_docs_search", new Dictionary<string, object?>
        {
            { "question", "how to implement mcp server in azure" }
        });
        using var activity = new Activity("test-activity").Start();

        // Act - Call CallToolHandler, which should initialize tools first
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - The tool call should succeed
        Assert.NotNull(result);
        Assert.False(result.IsError);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);

        // Verify the content
        var textContent = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textContent);
        Assert.Equal("Tool executed successfully", textContent.Text);
        activity.AssertTagEquals(TagName.ToolName, "microsoft_docs_search");
        activity.AssertTagEquals(TagName.ToolArea, "test-server");
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
    }

    [Fact]
    public async Task MockMcpClient_WithExtensionMethods_WorksCorrectly()
    {
        // Arrange
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("docs-search", "Azure documentation", args =>
            {
                var query = args?.GetValueOrDefault("query")?.ToString() ?? "";
                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = $"Azure documentation: here is some content about {query}" }],
                    IsError = false
                };
            })
            .AddTool("echo", "Echo tool", args =>
            {
                var message = args?.GetValueOrDefault("message")?.ToString() ?? "No message";
                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = $"Echo: {message}" }],
                    IsError = false
                };
            });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);

        // Act & Assert - List tools
        var listRequest = McpTestUtilities.CreateToolListRequest();
        var listResult = await toolLoader.ListToolsHandler(listRequest, TestContext.Current.CancellationToken);
        Assert.NotNull(listResult);
        Assert.Equal(2, listResult.Tools.Count);
        Assert.Contains(listResult.Tools, t => t.Name == "docs-search");
        Assert.Contains(listResult.Tools, t => t.Name == "echo");

        // Act & Assert - Call search tool
        var searchRequest = McpTestUtilities.CreateToolCallRequest("docs-search", new Dictionary<string, object?>
        {
            { "query", "MCP implementation" }
        });

        var searchResult = await toolLoader.CallToolHandler(searchRequest, TestContext.Current.CancellationToken);
        Assert.NotNull(searchResult);
        Assert.False(searchResult.IsError);

        var searchContent = searchResult.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(searchContent);
        Assert.Contains("MCP implementation", searchContent.Text);
        Assert.Contains("Azure documentation", searchContent.Text);

        // Act & Assert - Call echo tool
        var echoRequest = McpTestUtilities.CreateToolCallRequest("echo", new Dictionary<string, object?>
        {
            { "message", "Hello MCP!" }
        });
        var echoResult = await toolLoader.CallToolHandler(echoRequest, TestContext.Current.CancellationToken);
        Assert.NotNull(echoResult);
        Assert.False(echoResult.IsError);
        var echoContent = echoResult.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(echoContent);
        Assert.Equal("Echo: Hello MCP!", echoContent.Text);
    }

    [Fact]
    public async Task ListToolsHandler_WithReadOnlyOption_FilterToolsWithNullAnnotations()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "readonly-tool",
            Description = "Read-only tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var toolWithoutAnnotations = new Tool
        {
            Name = "tool-no-annotations",
            Description = "Tool without annotations",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = null  // No annotations
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Read-only result" }], IsError = false })
            .AddTool(toolWithoutAnnotations, _ => new CallToolResult { Content = [new TextContentBlock { Text = "No annotations result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When ReadOnly is enabled, only tools with ReadOnlyHint = true should be returned
        // Tools with null annotations should be filtered out
        Assert.Single(result.Tools);
        var returnedTool = result.Tools.First();
        Assert.Equal("readonly-tool", returnedTool.Name);
        Assert.True(returnedTool.Annotations?.ReadOnlyHint == true);

        // Verify that the tool without annotations was filtered out
        Assert.DoesNotContain(result.Tools, t => t.Name == "tool-no-annotations");
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeOwnedResourcesOnly()
    {
        // Arrange
        var (toolLoader, mockDiscoveryStrategy) = CreateToolLoaderAndDiscoveryStrategy();

        // Act
        await toolLoader.DisposeAsync();

        // Assert - Discovery strategy should NOT be disposed (it's owned by DI container)
        await mockDiscoveryStrategy.DidNotReceive().DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_ShouldClearInternalCollections()
    {
        // Arrange
        var (toolLoader, mockDiscoveryStrategy) = CreateToolLoaderAndDiscoveryStrategy();

        // Initialize tool loader by calling ListToolsHandler
        var request = McpTestUtilities.CreateToolListRequest();
        await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Act
        await toolLoader.DisposeAsync();

        // Assert - After disposal, calling operations should work but with empty state
        // (This tests that collections were cleared)
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);
        Assert.NotNull(result.Tools);
        // Tools might be re-populated from discovery strategy, but internal state was cleared
    }

    [Fact]
    public async Task DisposeAsync_ShouldBeIdempotent()
    {
        // Arrange
        var (toolLoader, _) = CreateToolLoaderAndDiscoveryStrategy();

        // Act - dispose multiple times
        await toolLoader.DisposeAsync();
        await toolLoader.DisposeAsync();
        await toolLoader.DisposeAsync();

        // Assert - should not throw
        // (Idempotency is verified by not throwing exceptions)
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeInitializationSemaphore()
    {
        // Arrange
        var (toolLoader, _) = CreateToolLoaderAndDiscoveryStrategy();

        // Act
        await toolLoader.DisposeAsync();

        // Assert - This tests that the semaphore is disposed
        // If the semaphore wasn't disposed properly, subsequent operations might have issues
        // but this is mainly for coverage and resource cleanup verification
    }

    [Fact]
    public async Task ListToolsHandler_WithMultipleServers_InitializesConcurrently()
    {
        // Arrange - Create multiple servers with controlled async initialization
        var tcs1 = new TaskCompletionSource<bool>();
        var tcs2 = new TaskCompletionSource<bool>();
        var tcs3 = new TaskCompletionSource<bool>();

        var client1Builder = new MockMcpClientBuilder()
            .AddTool("tool-1", "Tool from server 1", "Response 1");
        var client2Builder = new MockMcpClientBuilder()
            .AddTool("tool-2", "Tool from server 2", "Response 2");
        var client3Builder = new MockMcpClientBuilder()
            .AddTool("tool-3", "Tool from server 3", "Response 3");

        // Create a mock discovery strategy that delays client creation
        var mockDiscoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();

        var server1 = Substitute.For<IMcpServerProvider>();
        server1.CreateMetadata().Returns(new McpServerMetadata("server-1", "server-1", "Server 1"));
        var server2 = Substitute.For<IMcpServerProvider>();
        server2.CreateMetadata().Returns(new McpServerMetadata("server-2", "server-2", "Server 2"));
        var server3 = Substitute.For<IMcpServerProvider>();
        server3.CreateMetadata().Returns(new McpServerMetadata("server-3", "server-3", "Server 3"));

        mockDiscoveryStrategy.DiscoverServersAsync(Arg.Any<CancellationToken>())
            .Returns([server1, server2, server3]);

        // Set up GetOrCreateClientAsync to wait on TaskCompletionSource to simulate concurrent operations
        var client1 = client1Builder.Build();
        var client2 = client2Builder.Build();
        var client3 = client3Builder.Build();

        mockDiscoveryStrategy.GetOrCreateClientAsync("server-1", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await tcs1.Task; // Wait for signal
                return client1;
            });

        mockDiscoveryStrategy.GetOrCreateClientAsync("server-2", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await tcs2.Task; // Wait for signal
                return client2;
            });

        mockDiscoveryStrategy.GetOrCreateClientAsync("server-3", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await tcs3.Task; // Wait for signal
                return client3;
            });

        var toolLoader = CreateToolLoader(mockDiscoveryStrategy);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act - Start initialization (it will block on TaskCompletionSources)
        var listToolsTask = toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Give time for all GetOrCreateClientAsync calls to be invoked concurrently
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // Verify all three GetOrCreateClientAsync were called (proving concurrent execution)
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-1", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-2", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-3", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());

        // Release all servers concurrently in reverse order to test proper synchronization
        tcs3.SetResult(true);
        tcs1.SetResult(true);
        tcs2.SetResult(true);

        // Wait for initialization to complete
        var result = await listToolsTask;

        // Assert - All tools should be loaded successfully
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Equal(3, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == "tool-1");
        Assert.Contains(result.Tools, t => t.Name == "tool-2");
        Assert.Contains(result.Tools, t => t.Name == "tool-3");

        // Verify no race conditions - calling again should use cached results without re-initialization
        var cachedRequest = McpTestUtilities.CreateToolListRequest();
        var cachedResult = await toolLoader.ListToolsHandler(cachedRequest, TestContext.Current.CancellationToken);
        Assert.Equal(3, cachedResult.Tools.Count);

        // Verify GetOrCreateClientAsync was NOT called again (proves caching works)
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-1", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-2", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
        _ = mockDiscoveryStrategy.Received(1).GetOrCreateClientAsync("server-3", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListAndCallTools_ConcurrentInitialization_PublishesCompleteMap()
    {
        await using var client = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test tool", "Tool response")
            .Build();
        var creation = new TaskCompletionSource<McpClient>(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = Substitute.For<IMcpServerProvider>();
        provider.CreateMetadata().Returns(new McpServerMetadata("external", "external", "External server"));
        var discovery = Substitute.For<IMcpDiscoveryStrategy>();
        discovery.DiscoverServersAsync(Arg.Any<CancellationToken>()).Returns([provider]);
        discovery.GetOrCreateClientAsync("external", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(creation.Task);
        await using var loader = CreateToolLoader(discovery);
        var lists = Enumerable.Range(0, 8).Select(_ => loader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken).AsTask()).ToArray();
        var calls = Enumerable.Range(0, 8).Select(_ => loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("test-tool"), TestContext.Current.CancellationToken).AsTask()).ToArray();

        try
        {
            Assert.All(lists, task => Assert.False(task.IsCompleted));
            Assert.All(calls, task => Assert.False(task.IsCompleted));
        }
        finally
        {
            creation.TrySetResult(client);
        }

        var listResults = await Task.WhenAll(lists);
        var callResults = await Task.WhenAll(calls);

        Assert.All(listResults, result => Assert.Equal("test-tool", Assert.Single(result.Tools).Name));
        Assert.All(callResults, result =>
        {
            Assert.NotEqual(true, result.IsError);
            Assert.Equal("Tool response", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        });
        await discovery.Received(1).DiscoverServersAsync(Arg.Any<CancellationToken>());
        await discovery.Received(1).GetOrCreateClientAsync(
            "external", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListToolsHandler_WhenCancellationOccursDuringInitialization_AllowsRetry()
    {
        // Arrange - Create a server with controlled cancellation
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test Tool", "Response");

        var mockDiscoveryStrategy = Substitute.For<IMcpDiscoveryStrategy>();
        var server = Substitute.For<IMcpServerProvider>();
        server.CreateMetadata().Returns(new McpServerMetadata("test-server", "test-server", "Test Server"));

        mockDiscoveryStrategy.DiscoverServersAsync(Arg.Any<CancellationToken>())
            .Returns([server]);

        // First call: throw OperationCanceledException
        var firstCall = true;
        mockDiscoveryStrategy.GetOrCreateClientAsync("test-server", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (firstCall)
                {
                    firstCall = false;
                    throw new OperationCanceledException("Initialization canceled");
                }
                return clientBuilder.Build();
            });

        var toolLoader = CreateToolLoader(mockDiscoveryStrategy);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act & Assert - First call should throw OperationCanceledException
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken));

        // Act & Assert - Second call should succeed (proving initialization wasn't marked complete)
        var retryRequest = McpTestUtilities.CreateToolListRequest();
        var result = await toolLoader.ListToolsHandler(retryRequest, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Single(result.Tools);
        Assert.Equal("test-tool", result.Tools.First().Name);

        // Verify GetOrCreateClientAsync was called twice (once failed, once succeeded)
        _ = mockDiscoveryStrategy.Received(2).GetOrCreateClientAsync("test-server", Arg.Any<McpClientOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListToolsHandler_WithToolPrefix_ExposesToolsWithPrefix()
    {
        // Arrange
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("create_agent", "Create an agent", "Created")
            .AddTool("list_agents", "List agents", "Agents");

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("foundry", "foundry", "Foundry server", clientBuilder, toolPrefix: "foundry_")
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);

        // Act
        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        // Assert — exposed names have the prefix
        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == "foundry_create_agent");
        Assert.Contains(result.Tools, t => t.Name == "foundry_list_agents");
        // Original names must NOT appear
        Assert.DoesNotContain(result.Tools, t => t.Name == "create_agent");
        Assert.DoesNotContain(result.Tools, t => t.Name == "list_agents");
    }

    [Fact]
    public async Task CallToolHandler_WithToolPrefix_RoutesUsingOriginalName()
    {
        // Arrange — the upstream tool is "create_agent"; the client gets exposed as "foundry_create_agent"
        const string upstreamToolName = "create_agent";
        const string prefixedToolName = "foundry_create_agent";
        const string expectedResponse = "Agent created successfully";

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(upstreamToolName, "Create an agent", _ => new CallToolResult
            {
                Content = [new TextContentBlock { Text = expectedResponse }],
                IsError = false
            });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("foundry", "foundry", "Foundry server", clientBuilder, toolPrefix: "foundry_")
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);

        // Act — call using the prefixed name
        var result = await toolLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest(prefixedToolName),
            TestContext.Current.CancellationToken);

        // Assert — response comes back correctly
        Assert.NotNull(result);
        Assert.False(result.IsError);
        var text = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(text);
        Assert.Equal(expectedResponse, text.Text);
    }

    [Fact]
    public async Task ListToolsHandler_WithNoToolPrefix_ExposesToolsUnchanged()
    {
        // Arrange — server with no toolPrefix configured
        var clientBuilder = new MockMcpClientBuilder()
            .AddTool("search_docs", "Search documentation", "Results");

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("docs", "docs", "Docs server", clientBuilder)
            .Build();

        var toolLoader = CreateToolLoader(discoveryStrategy);

        // Act
        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        // Assert — tool name is unchanged
        Assert.Single(result.Tools);
        Assert.Equal("search_docs", result.Tools[0].Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallToolHandler_WithReadOnlyMode_RejectsNonReadOnlyTool(bool filterReadOnlyTool)
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "readonly-tool",
            Description = "Read-only tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var writeTool = new Tool
        {
            Name = "write-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Read-only result" }], IsError = false })
            .AddTool(writeTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Write result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };
        if (filterReadOnlyTool)
        {
            configuration.Tool = ["write-tool"];
        }

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);

        // Act - Try to call the non-read-only tool directly
        var request = McpTestUtilities.CreateToolCallRequest("write-tool");
        using var activity = new Activity("test-activity").Start();
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject the tool call due to read-only mode
        Assert.NotNull(result);
        Assert.True(result.IsError);
        activity.AssertTagEquals(TagName.ToolArea, "test-server");
        activity.AssertTagEquals(TagName.ToolName, "write-tool");
        var errorText = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(errorText);
        Assert.Contains("read-only mode", errorText.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithReadOnlyMode_AllowsReadOnlyTool()
    {
        // Arrange
        var readOnlyTool = new Tool
        {
            Name = "readonly-tool",
            Description = "Read-only tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = true }
        };

        var writeTool = new Tool
        {
            Name = "write-tool",
            Description = "Write tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new ToolAnnotations { ReadOnlyHint = false }
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(readOnlyTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Read-only result" }], IsError = false })
            .AddTool(writeTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Write result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);

        // Act - Call the read-only tool
        var request = McpTestUtilities.CreateToolCallRequest("readonly-tool");
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should allow execution of read-only tool
        Assert.NotNull(result);
        Assert.False(result.IsError);
        var textContent = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textContent);
        Assert.Equal("Read-only result", textContent.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithHttpMode_RejectsLocalRequiredTool()
    {
        // Arrange
        var localRequiredTool = new Tool
        {
            Name = "local-tool",
            Description = "Local required tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, true)]
        };

        var remoteTool = new Tool
        {
            Name = "remote-tool",
            Description = "Remote tool",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = new(),
            Meta = [new(McpHelper.LocalRequiredHintMetaKey, false)]
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(localRequiredTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Local result" }], IsError = false })
            .AddTool(remoteTool, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Remote result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { Transport = TransportTypes.Http };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);

        // Act - Try to call the local-required tool in HTTP mode
        var request = McpTestUtilities.CreateToolCallRequest("local-tool");
        using var activity = new Activity("test-activity").Start();
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject the tool call due to HTTP mode
        Assert.NotNull(result);
        Assert.True(result.IsError);
        activity.AssertTagEquals(TagName.ToolArea, "test-server");
        activity.AssertTagEquals(TagName.ToolName, "local-tool");
        var errorText = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(errorText);
        Assert.Contains("HTTP mode", errorText.Text);
    }

    [Fact]
    public async Task CallToolHandler_WithReadOnlyToolWithNullAnnotations_RejectsInReadOnlyMode()
    {
        // Arrange - tool with null annotations should be rejected in read-only mode
        var toolWithoutAnnotations = new Tool
        {
            Name = "no-annotations-tool",
            Description = "Tool without annotations",
            InputSchema = JsonDocument.Parse("""{"type": "object", "properties": {}}""").RootElement,
            Annotations = null
        };

        var clientBuilder = new MockMcpClientBuilder()
            .AddTool(toolWithoutAnnotations, _ => new CallToolResult { Content = [new TextContentBlock { Text = "Result" }], IsError = false });

        var discoveryStrategy = new MockMcpDiscoveryStrategyBuilder()
            .AddServer("test-server", "test-server", "Test Server Description", clientBuilder)
            .Build();

        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };

        var toolLoader = CreateToolLoader(discoveryStrategy, configuration);

        // Act - Try to call a tool with null annotations in read-only mode
        var request = McpTestUtilities.CreateToolCallRequest("no-annotations-tool");
        using var activity = new Activity("test-activity").Start();
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject since null annotations means ReadOnlyHint is not true
        Assert.NotNull(result);
        Assert.True(result.IsError);
        activity.AssertTagEquals(TagName.ToolArea, "test-server");
        activity.AssertTagEquals(TagName.ToolName, "no-annotations-tool");
        var errorText = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(errorText);
        Assert.Contains("read-only mode", errorText.Text);
    }
}
