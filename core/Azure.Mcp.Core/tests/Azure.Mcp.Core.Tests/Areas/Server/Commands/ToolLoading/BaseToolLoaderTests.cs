#pragma warning disable MCP9005 // Deprecated Sampling/Logging APIs - backward compat during Phase 1
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Core.Tests.Areas.Server.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands.ToolLoading;

public class BaseToolLoaderTests
{
#pragma warning disable MCPEXP002 // Verify that genuine alternate results remain untouched.
    [Fact]
    public async Task SerializeToolResultAsync_PreservesAlternateResult()
    {
        var alternate = ResultOrAlternate<CallToolResult>.FromAlternate(
            new CallToolResult { Content = [new TextContentBlock { Text = "Alternate" }] },
            ServerJsonContext.Default.CallToolResult);
        var request = McpTestUtilities.CreateToolCallRequest("tool");

        var result = await McpProtocolCompatibility.SerializeToolResultAsync(
            request, (_, token) =>
            {
                Assert.Equal(TestContext.Current.CancellationToken, token);
                return ValueTask.FromResult(alternate);
            }, TestContext.Current.CancellationToken);

        Assert.Same(alternate, result);
    }
#pragma warning restore MCPEXP002

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SampleAsync_WithAnnotatedContent_PreservesAnnotations(bool forwardSampling)
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Sampling = new SamplingCapability() });
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(new JsonRpcResponse
            {
                Result = new JsonObject
                {
                    ["role"] = "assistant",
                    ["model"] = "test-model",
                    ["content"] = new JsonObject
                    {
                        ["type"] = "text",
                        ["text"] = "Test response",
                        ["annotations"] = new JsonObject { ["priority"] = 0.5 }
                    }
                }
            });

        var request = new CreateMessageRequestParams
        {
            MaxTokens = 10,
            Messages = [new SamplingMessage
            {
                Role = Role.User,
                Content = [new TextContentBlock { Text = "Test request", Annotations = new Annotations { Priority = 0.25f } }]
            }]
        };
        var result = forwardSampling
            ? await BaseToolLoader.CreateClientOptions(server).Handlers.SamplingHandler!(
                request, default!, TestContext.Current.CancellationToken)
            : await BaseToolLoader.SampleAsync(server, request, TestContext.Current.CancellationToken);

        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("Test response", content.Text);
        Assert.NotNull(content.Annotations);
        Assert.Equal(0.5f, content.Annotations.Priority);
        await server.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(sent => sent.Method == RequestMethods.SamplingCreateMessage
                && sent.Params!["maxTokens"]!.GetValue<int>() == 10
                && sent.Params["messages"]![0]!["content"]!["annotations"]!["priority"]!.GetValue<float>() == 0.25f),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SampleAsync_WithOutgoingInterceptor_UsesRequestScopedServer()
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Sampling = new SamplingCapability() });
        var called = false;
#pragma warning disable MCPEXP002 // Verify request routing through the SDK's interceptor facade.
        var interceptedServer = server.WithOutgoingRequestInterceptor((method, parameters, token) =>
        {
            called = true;
            Assert.Equal(RequestMethods.SamplingCreateMessage, method);
            Assert.Equal(10, parameters!["maxTokens"]!.GetValue<int>());
            Assert.Equal(TestContext.Current.CancellationToken, token);
            return ValueTask.FromResult<JsonNode?>(new JsonObject
            {
                ["role"] = "assistant",
                ["model"] = "test-model",
                ["content"] = new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = "Intercepted",
                    ["annotations"] = new JsonObject { ["priority"] = 0.5 }
                }
            });
        });
#pragma warning restore MCPEXP002

        var result = await BaseToolLoader.SampleAsync(interceptedServer,
            new CreateMessageRequestParams { MaxTokens = 10 }, TestContext.Current.CancellationToken);

        Assert.True(called);
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("Intercepted", content.Text);
        Assert.Equal(0.5f, Assert.IsType<Annotations>(content.Annotations).Priority);
        await server.DidNotReceive().SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CallToolAsync_PreservesArgumentsAndResult()
    {
        IReadOnlyDictionary<string, object?>? received = null;
        using var document = JsonDocument.Parse("""{"nested":[1,true,null]}""");
        var client = new MockMcpClientBuilder()
            .AddTool("test-tool", "Test tool", arguments =>
            {
                received = arguments;
                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = "Error", Annotations = new Annotations { Priority = 0.5f } }],
                    IsError = true,
                    StructuredContent = document.RootElement.Clone(),
                    Meta = new JsonObject { ["source"] = "external" }
                };
            }).Build();
        await using var disposableClient = client;

        var result = await McpProtocolCompatibility.CallToolAsync(client, "test-tool",
            new Dictionary<string, object?> { ["object"] = document.RootElement.Clone(), ["number"] = 42, ["empty"] = null },
            TestContext.Current.CancellationToken);

        Assert.NotNull(received);
        Assert.Equal(42, received["number"]);
        Assert.Null(received["empty"]);
        Assert.Equal(JsonValueKind.Array, Assert.IsType<JsonElement>(received["object"]).GetProperty("nested").ValueKind);
        Assert.True(result.IsError);
        Assert.Equal("external", result.Meta!["source"]!.GetValue<string>());
        Assert.Equal(3, result.StructuredContent!.Value.GetProperty("nested").GetArrayLength());
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal(0.5f, Assert.IsType<Annotations>(content.Annotations).Priority);
    }

    [Fact]
    public async Task SampleAsync_WithoutSamplingCapability_RejectsRequest()
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities());

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await BaseToolLoader.SampleAsync(server, new CreateMessageRequestParams { MaxTokens = 10 }, TestContext.Current.CancellationToken));

        await server.DidNotReceive().SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SampleAsync_WithCanceledRequest_PropagatesCancellation()
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Sampling = new SamplingCapability() });
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), cancellationSource.Token)
            .Returns<Task<JsonRpcResponse>>(_ => throw new OperationCanceledException(cancellationSource.Token));

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await BaseToolLoader.SampleAsync(server, new CreateMessageRequestParams { MaxTokens = 10 }, cancellationSource.Token));

        Assert.Equal(cancellationSource.Token, exception.CancellationToken);
    }

    [Fact]
    public async Task SampleAsync_WithProtocolError_PropagatesError()
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Sampling = new SamplingCapability() });
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<JsonRpcResponse>(new McpProtocolException("Sampling failed.", McpErrorCode.InternalError)));

        var exception = await Assert.ThrowsAsync<McpProtocolException>(async () =>
            await BaseToolLoader.SampleAsync(server, new CreateMessageRequestParams { MaxTokens = 10 }, TestContext.Current.CancellationToken));

        Assert.Equal(McpErrorCode.InternalError, exception.ErrorCode);
        Assert.Contains("Sampling failed.", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("Unknown")]
    [InlineData("storage_missing")]
    [InlineData(" storage_alpha ")]
    public void ResolveSampledCommandName_RejectsInvalidOrUnavailableNames(string? commandName)
    {
        Tool[] availableTools = [new() { Name = "storage_alpha" }, new() { Name = "Unknown" }];

        Assert.Null(BaseToolLoader.ResolveSampledCommandName(commandName, availableTools));
    }

    [Theory]
    [InlineData("storage_alpha")]
    [InlineData("STORAGE_ALPHA")]
    public void ResolveSampledCommandName_ReturnsCanonicalName(string commandName)
    {
        Tool[] availableTools = [new() { Name = "storage_beta" }, new() { Name = "storage_alpha" }];

        Assert.Equal("storage_alpha", BaseToolLoader.ResolveSampledCommandName(commandName, availableTools));
    }

    [Fact]
    public void ResolveSampledCommandName_WithEmptyCatalog_ReturnsNull()
    {
        Assert.Null(BaseToolLoader.ResolveSampledCommandName("storage_alpha", []));
    }

    [Fact]
    public void CreateUnknownCommandResult_ReturnsSortedDistinctNamesOnly()
    {
        var result = BaseToolLoader.CreateUnknownCommandResult(
            "storage", "invalid_command", ["storage_zeta", "storage_alpha", "storage_zeta", "storage_middle"]);

        AssertUnknownCommandResult(result, "storage", "invalid_command",
            "storage_alpha", "storage_middle", "storage_zeta");
    }

    [Fact]
    public void CreateUnknownCommandResult_WithEmptyCatalog_ExplainsNoCommandsAreAvailable()
    {
        var result = BaseToolLoader.CreateUnknownCommandResult("storage", "invalid_command", []);

        AssertUnknownCommandResult(result, "storage", "invalid_command");
    }

    [Fact]
    public void CreateUnknownCommandResult_IncludesAllNamesWithoutTruncation()
    {
        var names = Enumerable.Range(0, 150).Select(index => $"storage_command_{index:D3}").ToArray();

        var result = BaseToolLoader.CreateUnknownCommandResult("storage", "invalid_command", names.Reverse());

        AssertUnknownCommandResult(result, "storage", "invalid_command", names);
    }

    internal static string AssertUnknownCommandResult(
        CallToolResult result, string toolName, string commandName, params string[] availableNames)
    {
        Assert.True(result.IsError);
        Assert.False(result.StructuredContent.HasValue);
        Assert.Null(result.Meta);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains($"'{commandName}'", text, StringComparison.Ordinal);
        Assert.Contains($"'{toolName}'", text, StringComparison.Ordinal);
        Assert.Contains("not available", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("""Use "learn=true" with an empty "intent" to get command descriptions and parameter schemas without executing a command.""",
            text, StringComparison.Ordinal);
        if (availableNames.Length == 0)
        {
            Assert.Contains("No commands are available for this tool in the current server configuration.", text);
            Assert.DoesNotContain("Available commands:", text);
            Assert.DoesNotContain("Select the command", text);
        }
        else
        {
            var namesLine = Assert.Single(text.Split('\n'), line => line.StartsWith("Available commands:", StringComparison.Ordinal));
            Assert.Equal($"Available commands: {string.Join(", ", availableNames)}", namesLine.TrimEnd('\r'));
            Assert.Contains("Select the command that best matches the current intent.", text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("\"description\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"inputSchema\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"outputSchema\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"annotations\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"_meta\"", text, StringComparison.Ordinal);
        return text;
    }

    internal static McpServer CreateSamplingServer(bool supportsSampling, string? samplingText = null, bool failSampling = false)
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities
        {
            Sampling = supportsSampling ? new SamplingCapability() : null
        });
        var response = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new CreateMessageResult
            {
                Role = Role.Assistant,
                Content = samplingText == null ? [] : [new TextContentBlock { Text = samplingText }],
                Model = "test-model"
            }, McpJsonUtilities.DefaultOptions.GetTypeInfo<CreateMessageResult>())
        };
        // Bound a buggy correction loop so it fails the call-count assertion instead of hanging the test.
        var samplingRequests = 0;
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => failSampling || ++samplingRequests > 1
                ? throw new InvalidOperationException("Sampling failed.")
                : response);
        return server;
    }

    internal static RequestContext<CallToolRequestParams> CreateCommandRequest(
        McpServer server,
        string? command = "invalid_command",
        string? intent = "list resources",
        bool learn = false,
        string parametersJson = "{}",
        string toolName = "storage")
    {
        using var parameters = JsonDocument.Parse(parametersJson);
        var arguments = new Dictionary<string, JsonElement>
        {
            ["parameters"] = parameters.RootElement.Clone()
        };
        if (command != null)
        {
            arguments["command"] = JsonSerializer.SerializeToElement(command, ServerJsonContext.Default.String);
        }
        if (intent != null)
        {
            arguments["intent"] = JsonSerializer.SerializeToElement(intent, ServerJsonContext.Default.String);
        }
        if (learn)
        {
            arguments["learn"] = JsonSerializer.SerializeToElement(true, ServerJsonContext.Default.Boolean);
        }

        return McpTestUtilities.CreateToolCallRequest(new CallToolRequestParams
        {
            Name = toolName,
            Arguments = arguments
        }, server);
    }

    [Fact]
    public void CreateClientOptions_WithNoCapabilities_ReturnsOptionsWithNoCapabilities()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns((ClientCapabilities?)null);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.NotNull(options.Handlers);
        Assert.Null(options.Handlers.SamplingHandler);
        Assert.Null(options.Handlers.ElicitationHandler);
    }

    [Fact]
    public void CreateClientOptions_WithEmptyCapabilities_ReturnsOptionsWithNoCapabilities()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities());

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.NotNull(options.Handlers);
        Assert.Null(options.Handlers.SamplingHandler);
        Assert.Null(options.Handlers.ElicitationHandler);
    }

    [Fact]
    public void CreateClientOptions_WithSamplingCapability_ReturnsOptionsWithSamplingOnly()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Sampling = new SamplingCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.NotNull(options.Handlers);
        Assert.NotNull(options.Handlers.SamplingHandler);
        Assert.Null(options.Handlers.ElicitationHandler);
    }

    [Fact]
    public void CreateClientOptions_WithElicitationCapability_ReturnsOptionsWithElicitationOnly()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Elicitation = new ElicitationCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.NotNull(options.Handlers);
        Assert.Null(options.Handlers.SamplingHandler);
        Assert.NotNull(options.Handlers.ElicitationHandler);
    }

    [Fact]
    public void CreateClientOptions_WithBothCapabilities_ReturnsOptionsWithBothCapabilities()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Sampling = new SamplingCapability(),
            Elicitation = new ElicitationCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.NotNull(options.Handlers);
        Assert.NotNull(options.Handlers.SamplingHandler);
        Assert.NotNull(options.Handlers.ElicitationHandler);
    }

    [Fact]
    public void CreateClientOptions_WithServerClientInfo_CopiesClientInfoToOptions()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var clientInfo = new Implementation
        {
            Name = "test-client",
            Version = "1.0.0"
        };
        mockServer.ClientInfo.Returns(clientInfo);
        mockServer.ClientCapabilities.Returns(new ClientCapabilities());

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.Equal(clientInfo, options.ClientInfo);
    }

    [Fact]
    public void CreateClientOptions_WithNullServerClientInfo_HandlesGracefully()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientInfo.Returns((Implementation?)null);
        mockServer.ClientCapabilities.Returns(new ClientCapabilities());

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);

        // Assert
        Assert.NotNull(options);
        Assert.Null(options.ClientInfo);
    }

    [Fact]
    public async Task CreateClientOptions_SamplingHandler_ValidatesRequestAndThrowsOnNull()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Sampling = new SamplingCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);
        Assert.NotNull(options.Handlers.SamplingHandler);

        // Assert - verify handler validates null request
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await options.Handlers.SamplingHandler(null!, default!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateClientOptions_SamplingHandler_DelegatesToServerSendRequestAsync()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Sampling = new SamplingCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        var samplingRequest = new CreateMessageRequestParams
        {
            MaxTokens = 1000,
            Messages =
            [
                new SamplingMessage
                {
                    Role = Role.User,
                    Content = [new TextContentBlock { Text = "Test message" }]
                }
            ]
        };

        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new CreateMessageResult
            {
                Role = Role.Assistant,
                Content = [new TextContentBlock { Text = "Mock response" }],
                Model = "test-model"
            }, McpJsonUtilities.DefaultOptions.GetTypeInfo<CreateMessageResult>())
        };

        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);
        Assert.NotNull(options.Handlers.SamplingHandler);

        await options.Handlers.SamplingHandler(samplingRequest, default!, TestContext.Current.CancellationToken);

        // Assert - verify SendRequestAsync was called with sampling method
        await mockServer.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(req => req.Method == "sampling/createMessage"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateClientOptions_ElicitationHandler_DelegatesToServerSendRequestAsync()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Elicitation = new ElicitationCapability()
            {
                Form = new(),
            }
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        var elicitationRequest = new ElicitRequestParams
        {
            Message = "Please enter your password:",
            RequestedSchema = new()
            {
                Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>()
                {
                    ["password"] = new ElicitRequestParams.StringSchema
                    {
                        Title = "password",
                        Description = "The user's password.",
                    }
                },
                Required = ["password"],
            }
        };

        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult { Action = "accept" })
        };

        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);
        Assert.NotNull(options.Handlers.ElicitationHandler);

        await options.Handlers.ElicitationHandler(elicitationRequest, TestContext.Current.CancellationToken);

        // Assert - verify SendRequestAsync was called with elicitation method
        await mockServer.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(req => req.Method == "elicitation/create"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateClientOptions_ElicitationHandler_ValidatesRequestAndThrowsOnNull()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        var capabilities = new ClientCapabilities
        {
            Elicitation = new ElicitationCapability()
        };
        mockServer.ClientCapabilities.Returns(capabilities);

        // Act
        var options = BaseToolLoader.CreateClientOptions(mockServer);
        Assert.NotNull(options.Handlers.ElicitationHandler);

        // Assert - verify handler validates null request
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await options.Handlers.ElicitationHandler.Invoke(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenElicitationDisabled_ProceedsWithoutConsent()
    {
        // Arrange
        var request = McpTestUtilities.CreateToolCallRequest("test-tool");
        var logger = Substitute.For<ILogger>();
        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, true, logger, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(result); // Should proceed
        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("elicitation is disabled")),
            null,
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenClientDoesNotSupportElicitation_RejectsOperation()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns((ClientCapabilities?)null); // No elicitation support
        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();
        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("does not support elicitation", ((TextContentBlock)result.Content[0]).Text);
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenUserAccepts_ProceedsWithOperation()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });
        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult
            {
                Action = "accept",
                Content = new Dictionary<string, JsonElement>
                {
                    ["decision"] = JsonSerializer.SerializeToElement("accept")
                }
            })
        };
        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(result); // Should proceed
        await mockServer.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(req => req.Method == "elicitation/create"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("cancel")]
    public async Task HandleSecretElicitation_WhenEnvelopeNotAcceptedWithAcceptDecision_RejectsOperation(string action)
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });
        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult
            {
                Action = action,
                Content = new Dictionary<string, JsonElement>
                {
                    ["decision"] = JsonSerializer.SerializeToElement("accept")
                }
            })
        };
        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("cancelled by user", ((TextContentBlock)result.Content[0]).Text);
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenUserSubmitsRejectDecision_RejectsOperation()
    {
        // Arrange - client submits the form (envelope action "accept") but the user selected
        // "Reject", so the selection is carried in Content["decision"]. The operation must NOT
        // execute in this scenario.
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });
        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult
            {
                Action = "accept",
                Content = new Dictionary<string, JsonElement>
                {
                    ["decision"] = JsonSerializer.SerializeToElement("reject")
                }
            })
        };
        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert - a rejected decision must block the operation
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("cancelled by user", ((TextContentBlock)result.Content[0]).Text);
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenAcceptEnvelopeButNoDecision_RejectsOperation()
    {
        // Arrange - envelope action is "accept" but no decision value is present. The handler
        // must treat this as not approved rather than assume approval.
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });
        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult { Action = "accept" })
        };
        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(mockResponse);

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert - a missing decision must block the operation
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("cancelled by user", ((TextContentBlock)result.Content[0]).Text);
    }

    [Fact]
    public async Task HandleSecretElicitation_UsesDecisionEnumSchema()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });

        JsonRpcRequest? capturedRequest = null;
        var mockResponse = new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult { Action = "accept" })
        };

        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedRequest = callInfo.Arg<JsonRpcRequest>();
                return mockResponse;
            });

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert - verify the schema has a decision single-select enum property with approve/reject
        Assert.NotNull(capturedRequest);
        Assert.NotNull(capturedRequest.Params);
        var elicitParams = JsonSerializer.Deserialize<ElicitRequestParams>(capturedRequest.Params.ToJsonString());
        Assert.NotNull(elicitParams);
        Assert.NotNull(elicitParams.RequestedSchema);
        Assert.NotNull(elicitParams.RequestedSchema.Properties);
        Assert.Single(elicitParams.RequestedSchema.Properties);
        Assert.True(elicitParams.RequestedSchema.Properties.ContainsKey("decision"));
        var decisionSchema = Assert.IsType<ElicitRequestParams.TitledSingleSelectEnumSchema>(elicitParams.RequestedSchema.Properties["decision"]);
        Assert.Equal("Decision", decisionSchema.Title);
        Assert.Equal("Approve or reject this sensitive operation.", decisionSchema.Description);
        Assert.NotNull(decisionSchema.OneOf);
        Assert.Equal(2, decisionSchema.OneOf.Count);
        Assert.Equal("Approve", decisionSchema.OneOf[0].Title);
        Assert.Equal("accept", decisionSchema.OneOf[0].Const);
        Assert.Equal("Reject", decisionSchema.OneOf[1].Title);
        Assert.Equal("reject", decisionSchema.OneOf[1].Const);
        Assert.NotNull(elicitParams.RequestedSchema.Required);
        Assert.Single(elicitParams.RequestedSchema.Required);
        Assert.Contains("decision", elicitParams.RequestedSchema.Required);
    }

    [Fact]
    public async Task HandleSecretElicitation_WhenExceptionOccurs_ReturnsErrorResult()
    {
        // Arrange
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() { Form = new() } });
        mockServer.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
                  .Returns<JsonRpcResponse>(_ => throw new InvalidOperationException("Elicitation failed"));

        var request = McpTestUtilities.CreateToolCallRequest("test-tool", mockServer);
        var logger = Substitute.For<ILogger>();

        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { Secret = true });

        // Act
        var result = await BaseToolLoader.HandleElicitationAsync(
            request, "test-tool", baseCommand, false, logger, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("Elicitation failed", ((TextContentBlock)result.Content[0]).Text);
    }

    [Theory]
    [InlineData(false, false, "stdio", false)] // Configuration isn't read-only, tool isn't read-only.
    [InlineData(true, true, "stdio", false)] // Configuration is read-only, tool is read-only.
    [InlineData(false, false, "stdio", true)] // Configuration is local mode, tool requires local access.
    [InlineData(true, true, "http", false)] // Configuration is remote mode, tool doesn't require local access.
    public void ShouldKeepBaseCommand_BaseCommandIsKeptAsExpected(bool configReadonly, bool toolReadonly, string transportType, bool toolLocalRequired)
    {
        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { ReadOnly = toolReadonly, LocalRequired = toolLocalRequired });

        var configuration = new ServerRuntimeConfiguration
        {
            ReadOnly = configReadonly,
            Transport = transportType
        };

        Assert.True(BaseToolLoader.ShouldKeepBaseCommand(baseCommand, configuration));
    }

    [Theory]
    [InlineData(true, false, "stdio", false)] // Configuration is read-only, tool isn't read-only.
    [InlineData(true, true, "http", true)] // Configuration is remote mode, tool requires local access.
    public void ShouldKeepBaseCommand_BaseCommandIsFilteredAsExpected(bool configReadonly, bool toolReadonly, string transportType, bool toolLocalRequired)
    {
        var baseCommand = Substitute.For<IBaseCommand>();
        baseCommand.Metadata.Returns(new ToolMetadata { ReadOnly = toolReadonly, LocalRequired = toolLocalRequired });

        var configuration = new ServerRuntimeConfiguration
        {
            ReadOnly = configReadonly,
            Transport = transportType
        };

        Assert.False(BaseToolLoader.ShouldKeepBaseCommand(baseCommand, configuration));
    }

    [Theory]
    [InlineData(false, false, "stdio", false)] // Configuration isn't read-only, tool isn't read-only.
    [InlineData(true, true, "stdio", false)] // Configuration is read-only, tool is read-only.
    [InlineData(false, false, "stdio", true)] // Configuration is local mode, tool requires local access.
    [InlineData(true, true, "http", false)] // Configuration is remote mode, tool doesn't require local access.
    public void ShouldKeepTool_BaseCommandIsKeptAsExpected(bool configReadonly, bool toolReadonly, string transportType, bool toolLocalRequired)
    {
        var tool = new Tool()
        {
            Name = "tool",
            Annotations = new ToolAnnotations()
            {
                ReadOnlyHint = toolReadonly
            },
            Meta = new JsonObject([new(McpHelper.LocalRequiredHintMetaKey, toolLocalRequired)])
        };

        var configuration = new ServerRuntimeConfiguration
        {
            ReadOnly = configReadonly,
            Transport = transportType
        };

        Assert.True(BaseToolLoader.ShouldKeepTool(tool, configuration));
    }

    [Theory]
    [InlineData(true, false, "stdio", false)] // Configuration is read-only, tool isn't read-only.
    [InlineData(true, true, "http", true)] // Configuration is remote mode, tool requires local access.
    public void ShouldKeepTool_BaseCommandIsFilteredAsExpected(bool configReadonly, bool toolReadonly, string transportType, bool toolLocalRequired)
    {
        var tool = new Tool()
        {
            Name = "tool",
            Annotations = new ToolAnnotations()
            {
                ReadOnlyHint = toolReadonly
            },
            Meta = new JsonObject([new(McpHelper.LocalRequiredHintMetaKey, toolLocalRequired)])
        };

        var configuration = new ServerRuntimeConfiguration
        {
            ReadOnly = configReadonly,
            Transport = transportType
        };

        Assert.False(BaseToolLoader.ShouldKeepTool(tool, configuration));
    }
}
