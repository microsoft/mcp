// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.FoundryExtensions.Commands;
using Azure.Mcp.Tools.FoundryExtensions.Models;
using Azure.Mcp.Tools.FoundryExtensions.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.FoundryExtensions.Tests;

public sealed class FoundryExtensionsTransportTests()
{
    [Theory]
    [InlineData(null, TransportTypes.StdIo)]
    [InlineData(StructuredOutputMode.Compact, TransportTypes.StdIo)]
    [InlineData(StructuredOutputMode.Duplicated, TransportTypes.StdIo)]
    [InlineData(null, TransportTypes.Http)]
    [InlineData(StructuredOutputMode.Compact, TransportTypes.Http)]
    [InlineData(StructuredOutputMode.Duplicated, TransportTypes.Http)]
    public async Task Tools_IncludeDefaultValuesInTextResults(StructuredOutputMode? mode, string transport)
    {
        var service = Substitute.For<IFoundryExtensionsService>();
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns(args => args[0]);
        var endpointValidator = Substitute.For<IEndpointValidator>();
        var commands = new Dictionary<string, IBaseCommand>
        {
            ["foundryextensions_knowledge_index_list"] = new KnowledgeIndexListCommand(service, endpointValidator),
            ["foundryextensions_knowledge_index_schema"] = new KnowledgeIndexSchemaCommand(service, endpointValidator),
            ["foundryextensions_openai_create-completion"] = new OpenAiCompletionsCreateCommand(service, resolver),
            ["foundryextensions_openai_embeddings-create"] = new OpenAiEmbeddingsCreateCommand(service, resolver),
            ["foundryextensions_openai_models-list"] = new OpenAiModelsListCommand(service, resolver),
            ["foundryextensions_openai_chat-completions-create"] = new OpenAiChatCompletionsCreateCommand(service, resolver),
            ["foundryextensions_resource_get"] = new ResourceGetCommand(NullLogger<ResourceGetCommand>.Instance, service, resolver)
        };
        Assert.All(commands.Values, command => Assert.Null(command.ResultTypeInfo));

        service.ListOpenAiModelsAsync("resource", "subscription", "group", null, Arg.Any<CancellationToken>())
            .Returns(new OpenAiModelsListResult(
                [new("deployment", "model", "", null, 0, null, null, null, new(false, false, false, false))],
                "resource"));
        service.CreateChatCompletionsAsync(
            "resource", "deployment", "subscription", "group", Arg.Any<List<object>>(),
            Arg.Any<int?>(), Arg.Any<double?>(), Arg.Any<double?>(), Arg.Any<double?>(), Arg.Any<double?>(),
            Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<AuthMethod>(),
            Arg.Any<CancellationToken>())
            .Returns(new ChatCompletionResult("id", "chat.completion", 0, "model",
                [new(0, new("assistant", "", null, null, null), "stop", null)], new(0, 0, 0), null));

        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(commands.ToDictionary(
            entry => entry.Key, entry => new CommandRegistration(entry.Value, "foundryextensions")));
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = mode,
            Transport = transport
        });
        await using var loader = new CommandFactoryToolLoader(
            new CommandContextAccessor(), factory, configuration, NullLogger<CommandFactoryToolLoader>.Instance);

        var tools = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        Assert.Equal(commands.Count, tools.Tools.Count);
        Assert.All(tools.Tools, tool => Assert.Null(tool.OutputSchema));

        var modelResult = await loader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(
            "foundryextensions_openai_models-list", new Dictionary<string, object?>
            {
                ["resource-name"] = "resource",
                ["resource-group"] = "group",
                ["subscription"] = "subscription"
            }), TestContext.Current.CancellationToken);
        AssertToolResult(modelResult, """
            {"modelsListResult":{"models":[{"deploymentName":"deployment","modelName":"model","modelVersion":"","capacity":0,"capabilities":{"completions":false,"embeddings":false,"chatCompletions":false,"fineTuning":false}}],"resourceName":"resource"},"resourceName":"resource"}
            """);

        var chatResult = await loader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(
            "foundryextensions_openai_chat-completions-create", new Dictionary<string, object?>
            {
                ["resource-name"] = "resource",
                ["resource-group"] = "group",
                ["subscription"] = "subscription",
                ["deployment"] = "deployment",
                ["message-array"] = """[{"role":"user","content":"hello"}]"""
            }), TestContext.Current.CancellationToken);
        AssertToolResult(chatResult, """
            {"result":{"id":"id","object":"chat.completion","created":0,"model":"model","choices":[{"index":0,"message":{"role":"assistant","content":""},"finish_reason":"stop"}],"usage":{"prompt_tokens":0,"completion_tokens":0,"total_tokens":0}},"resourceName":"resource","deploymentName":"deployment"}
            """);
    }

    private static void AssertToolResult(CallToolResult result, string expectedJson)
    {
        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        using var actual = JsonDocument.Parse(text);
        using var expected = JsonDocument.Parse(expectedJson);
        Assert.Equal(200, actual.RootElement.GetProperty("status").GetInt32());
        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement.GetProperty("results")));
    }
}
