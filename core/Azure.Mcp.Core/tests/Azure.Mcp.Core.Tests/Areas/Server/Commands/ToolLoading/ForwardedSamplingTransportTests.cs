// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#pragma warning disable MCP9005 // Sampling remains supported for proxy clients.

using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands.ToolLoading;

public class ForwardedSamplingTransportTests()
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("annotated", "plain")]
    [InlineData("icon", "plain")]
    [InlineData("nested", "plain")]
    [InlineData("plain", "annotated")]
    [InlineData("plain", "icon")]
    [InlineData("plain", "nested")]
    public async Task ChildSampling_RoundTripsContent(string requestContent, string responseContent)
    {
        var forwarded = new TaskCompletionSource<JsonRpcRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var parent = CreateSamplingServer(responseContent, forwarded);
        var incoming = Channel.CreateUnbounded<JsonRpcMessage>();
        var reply = new TaskCompletionSource<JsonRpcMessageWithId>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var client = await CreateClientAsync(parent, incoming, message =>
        {
            if (message is JsonRpcMessageWithId response && response.Id.ToString() == "sampling")
            {
                reply.TrySetResult(response);
            }
        });
        Assert.Equal("2025-11-25", client.NegotiatedProtocolVersion);

        await incoming.Writer.WriteAsync(new JsonRpcRequest
        {
            Id = new RequestId("sampling"),
            Method = RequestMethods.SamplingCreateMessage,
            Params = CreateSamplingRequest(requestContent)
        }, TestContext.Current.CancellationToken);

        var message = await reply.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (message is JsonRpcError error)
        {
            Assert.Fail($"Child sampling failed: {error.Error.Message}");
        }

        var result = Assert.IsType<JsonRpcResponse>(message).Result!;
        AssertContent(result["content"]!, "response", responseContent);

        var request = await forwarded.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(10, request.Params!["maxTokens"]!.GetValue<int>());
        AssertContent(request.Params["messages"]![0]!["content"]!, "request", requestContent);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("annotated", "plain")]
    [InlineData("icon", "plain")]
    [InlineData("nested", "plain")]
    [InlineData("plain", "annotated")]
    [InlineData("plain", "icon")]
    [InlineData("plain", "nested")]
    public async Task ChildToolCall_WithSamplingInput_RoundTripsContent(string requestContent, string responseContent)
    {
        var forwarded = new TaskCompletionSource<JsonRpcRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var parent = CreateSamplingServer(responseContent, forwarded);
        var incoming = Channel.CreateUnbounded<JsonRpcMessage>();
        var retry = new TaskCompletionSource<JsonRpcRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        await using var client = await CreateClientAsync(parent, incoming, message =>
        {
            if (message is not JsonRpcRequest request || request.Method != RequestMethods.ToolsCall)
            {
                return;
            }

            var call = Interlocked.Increment(ref calls);
            var result = call == 1
                ? new JsonObject
                {
                    ["resultType"] = "input_required",
                    ["requestState"] = "state",
                    ["inputRequests"] = new JsonObject
                    {
                        ["sampling-id"] = new JsonObject
                        {
                            ["method"] = RequestMethods.SamplingCreateMessage,
                            ["params"] = CreateSamplingRequest(requestContent)
                        }
                    }
                }
                : new JsonObject { ["content"] = new JsonArray(CreateContent("complete", "plain")) };

            if (call > 1)
            {
                retry.TrySetResult(request);
            }

            incoming.Writer.TryWrite(new JsonRpcResponse { Id = request.Id, Result = result });
        }, useMultiRoundTrip: true);
        Assert.Equal("2026-07-28", client.NegotiatedProtocolVersion);

        var result = await client.CallToolAsync("test-tool", cancellationToken: TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("complete", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);

        var sent = await retry.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("state", sent.Params!["requestState"]!.GetValue<string>());
        AssertContent(sent.Params["inputResponses"]!["sampling-id"]!["content"]!, "response", responseContent);

        var request = await forwarded.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        AssertContent(request.Params!["messages"]![0]!["content"]!, "request", requestContent);
    }

    private static McpServer CreateSamplingServer(string contentKind, TaskCompletionSource<JsonRpcRequest> forwarded)
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Sampling = new SamplingCapability() });
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            forwarded.TrySetResult(call.ArgAt<JsonRpcRequest>(0));
            return Task.FromResult(new JsonRpcResponse
            {
                Result = new JsonObject
                {
                    ["role"] = "assistant",
                    ["model"] = "test-model",
                    ["content"] = CreateContent("response", contentKind)
                }
            });
        });
        return server;
    }

    private static JsonObject CreateSamplingRequest(string contentKind) => new()
    {
        ["maxTokens"] = 10,
        ["messages"] = new JsonArray(new JsonObject
        {
            ["role"] = "user",
            ["content"] = CreateContent("request", contentKind)
        })
    };

    private static JsonObject CreateContent(string text, string contentKind)
    {
        if (contentKind == "icon")
        {
            return new JsonObject
            {
                ["type"] = "resource_link",
                ["name"] = text,
                ["uri"] = "https://example.test/resource",
                ["icons"] = new JsonArray(new JsonObject { ["src"] = "https://example.test/icon.png" })
            };
        }
        if (contentKind == "nested")
        {
            return new JsonObject
            {
                ["type"] = "tool_result",
                ["toolUseId"] = "tool-use",
                ["content"] = new JsonArray(CreateContent(text, "annotated"))
            };
        }

        var content = new JsonObject { ["type"] = "text", ["text"] = text };
        if (contentKind == "annotated")
        {
            content["annotations"] = new JsonObject { ["priority"] = 0.5 };
        }
        return content;
    }

    private static void AssertContent(JsonNode content, string text, string contentKind)
    {
        if (contentKind == "icon")
        {
            Assert.Equal(text, content["name"]!.GetValue<string>());
            Assert.Equal("https://example.test/icon.png", content["icons"]![0]!["src"]!.GetValue<string>());
            return;
        }
        if (contentKind == "nested")
        {
            Assert.Equal("tool-use", content["toolUseId"]!.GetValue<string>());
            AssertContent(content["content"]![0]!, text, "annotated");
            return;
        }

        Assert.Equal(text, content["text"]!.GetValue<string>());
        Assert.Equal(contentKind == "annotated" ? 0.5f : null, content["annotations"]?["priority"]?.GetValue<float>());
    }

    private static Task<McpClient> CreateClientAsync(
        McpServer parent, Channel<JsonRpcMessage> incoming, Action<JsonRpcMessage> onSend, bool useMultiRoundTrip = false)
    {
        var transport = Substitute.For<ITransport>();
        transport.MessageReader.Returns(incoming.Reader);
        transport.DisposeAsync().Returns(_ =>
        {
            incoming.Writer.TryComplete();
            return ValueTask.CompletedTask;
        });
        transport.SendMessageAsync(Arg.Any<JsonRpcMessage>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var message = call.ArgAt<JsonRpcMessage>(0);
            if (message is JsonRpcRequest { Method: RequestMethods.ServerDiscover } discovery)
            {
                incoming.Writer.TryWrite(new JsonRpcResponse
                {
                    Id = discovery.Id,
                    Result = new JsonObject
                    {
                        ["supportedVersions"] = new JsonArray("2026-07-28"),
                        ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                        ["ttlMs"] = 0,
                        ["cacheScope"] = "private"
                    }
                });
            }
            else if (message is JsonRpcRequest { Method: RequestMethods.Initialize } request)
            {
                incoming.Writer.TryWrite(new JsonRpcResponse
                {
                    Id = request.Id,
                    Result = new JsonObject
                    {
                        ["protocolVersion"] = "2025-11-25",
                        ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                        ["serverInfo"] = new JsonObject { ["name"] = "child", ["version"] = "1.0" }
                    }
                });
            }
            else
            {
                onSend(message);
            }
            return Task.CompletedTask;
        });

        var clientTransport = Substitute.For<IClientTransport>();
        clientTransport.Name.Returns("child-test");
        clientTransport.ConnectAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(transport));
        var options = BaseToolLoader.CreateClientOptions(parent);
        options.ProtocolVersion = useMultiRoundTrip ? "2026-07-28" : "2025-11-25";
        options.ClientInfo = new Implementation { Name = "proxy", Version = "1.0" };
        return McpClient.CreateAsync(clientTransport, options, cancellationToken: TestContext.Current.CancellationToken);
    }
}
