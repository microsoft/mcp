// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Redis.Commands;
using Azure.Mcp.Tools.Redis.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;
using RedisResource = Azure.Mcp.Tools.Redis.Models.Resource;

namespace Azure.Mcp.Tools.Redis.Tests;

public sealed class RedisTransportCompatibilityTests
{
    private static readonly RedisJsonContext s_legacyContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
    });

    [Theory]
    [InlineData(TransportTypes.StdIo, null)]
    [InlineData(TransportTypes.StdIo, StructuredOutputMode.Duplicated)]
    [InlineData(TransportTypes.StdIo, StructuredOutputMode.Compact)]
    [InlineData(TransportTypes.Http, null)]
    [InlineData(TransportTypes.Http, StructuredOutputMode.Duplicated)]
    [InlineData(TransportTypes.Http, StructuredOutputMode.Compact)]
    public async Task Commands_PreserveMcpResultContracts(string transport, StructuredOutputMode? mode)
    {
        var resource = new RedisResource
        {
            Name = "cache",
            PublicNetworkAccess = false,
            ShardCount = 0,
            Identity = new() { SystemAssignedIdentity = new() { Enabled = false } },
            Zones = []
        };
        var service = Substitute.For<IRedisService>();
        service.ListResourcesAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new[] { resource });
        service.CreateResourceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<bool?>(), Arg.Any<bool?>(), Arg.Any<string[]?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(resource);
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns(call => call.Arg<string?>());

        IBaseCommand create = new ResourceCreateCommand(service, Substitute.For<ILogger<ResourceCreateCommand>>(), resolver);
        IBaseCommand list = new ResourceListCommand(service, Substitute.For<ILogger<ResourceListCommand>>(), resolver);
        Assert.Null(create.ResultTypeInfo);
        Assert.Null(list.ResultTypeInfo);
        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(new Dictionary<string, CommandRegistration>
        {
            ["redis_resource_create"] = new(create, "redis"),
            ["redis_resource_list"] = new(list, "redis")
        });
        factory.GetServiceArea(Arg.Any<string>()).Returns("redis");

        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            Transport = transport,
            StructuredOutputMode = mode,
            DangerouslyDisableElicitation = true
        });
        await using var loader = new CommandFactoryToolLoader(
            new CommandContextAccessor(), factory, configuration, Substitute.For<ILogger<CommandFactoryToolLoader>>());

        var discovery = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        Assert.Equal(2, discovery.Tools.Count);
        Assert.All(discovery.Tools, tool => Assert.Null(tool.OutputSchema));

        var arguments = new Dictionary<string, object?>
        {
            ["subscription"] = "sub123",
            ["resourceGroup"] = "test-rg",
            ["resource"] = "cache",
            ["location"] = "eastus"
        };
        var expectedCreate = JsonNode.Parse(JsonSerializer.Serialize(
            new ResourceCreateCommand.ResourceCreateCommandResult(resource),
            s_legacyContext.ResourceCreateCommandResult))!;
        expectedCreate["resource"]!["identity"]!["systemAssignedIdentity"]!["enabled"] = false;
        await AssertCallResult(loader, "redis_resource_create", arguments, expectedCreate);

        var expectedList = JsonNode.Parse(JsonSerializer.Serialize(
            new ResourceListCommand.ResourceListCommandResult([resource]),
            s_legacyContext.ResourceListCommandResult))!;
        expectedList["resources"]![0]!["identity"]!["systemAssignedIdentity"]!["enabled"] = false;
        await AssertCallResult(loader, "redis_resource_list", new Dictionary<string, object?> { ["subscription"] = "sub123" }, expectedList);
    }

    private static async Task AssertCallResult(CommandFactoryToolLoader loader, string tool, Dictionary<string, object?> arguments, JsonNode expected)
    {
        var result = await loader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(tool, arguments), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        using var document = JsonDocument.Parse(content.Text);
        Assert.Equal(200, document.RootElement.GetProperty("status").GetInt32());
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(document.RootElement.GetProperty("results").GetRawText())));
    }
}
