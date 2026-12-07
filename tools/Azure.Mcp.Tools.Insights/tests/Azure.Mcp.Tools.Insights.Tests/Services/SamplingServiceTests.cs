// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Insights.Services;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Insights.Tests.Services;

public class SamplingServiceTests
{
#pragma warning disable MCP9005 // Sampling remains supported for this tool.
    [Fact]
    public async Task SampleTextAsync_WithAnnotatedResponse_ReturnsText()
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

        var result = await new SamplingService().SampleTextAsync(
            server, "system", "user", 100, TestContext.Current.CancellationToken);

        Assert.Equal("Test response", result);
        await server.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(request => request.Method == RequestMethods.SamplingCreateMessage
                && request.Params!["maxTokens"]!.GetValue<int>() == 100
                && request.Params["systemPrompt"]!.GetValue<string>() == "system"
                && request.Params["messages"]![0]!["content"]!["text"]!.GetValue<string>() == "user"),
            TestContext.Current.CancellationToken);
    }
#pragma warning restore MCP9005

    [Fact]
    public async Task SampleTextAsync_NullServer_Throws()
    {
        var service = new SamplingService();

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            service.SampleTextAsync(null!, "system", "user", 100, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task SampleTextAsync_EmptyUserPrompt_Throws(string? userPrompt)
    {
        var service = new SamplingService();
        var server = Substitute.For<McpServer>();

        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            service.SampleTextAsync(server, "system", userPrompt!, 100, TestContext.Current.CancellationToken));
    }
}
