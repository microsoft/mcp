// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.ServiceFabric.Commands.ManagedCluster;
using Azure.Mcp.Tools.ServiceFabric.Models;
using Azure.Mcp.Tools.ServiceFabric.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ServiceFabric.Tests.ManagedCluster;

public sealed class ServiceFabricMcpOutputTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task NodeGet_PreservesMcpResult(StructuredOutputMode? mode)
    {
        var service = Substitute.For<IServiceFabricService>();
        service.ListManagedClusterNodes(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new ManagedClusterNode
                {
                    Id = "node-resource",
                    Properties = new ManagedClusterNodeProperties
                    {
                        Name = "primary_0",
                        NodeStatus = 0,
                        IsSeedNode = false,
                        NodeId = new NodeIdentifier { Id = "node-id" },
                        NodeDeactivationInfo = new NodeDeactivationInfo
                        {
                            NodeDeactivationIntent = 0,
                            NodeDeactivationTask = [],
                            PendingSafetyChecks = []
                        },
                        NodeTags = []
                    }
                },
                new ManagedClusterNode()
            ]);
        var command = new ManagedClusterNodeGetCommand(
            NullLogger<ManagedClusterNodeGetCommand>.Instance, service, CreateSubscriptionResolver());

        using var actual = await CallToolAsync(command, "servicefabric_managedcluster_node_get", mode, new()
        {
            ["subscription"] = "sub1",
            ["resource-group"] = "rg1",
            ["cluster"] = "cluster1"
        });
        using var expected = JsonDocument.Parse("""
            {
                "Nodes": [
                    {
                        "id": "node-resource",
                        "properties": {
                            "Name": "primary_0",
                            "NodeStatus": 0,
                            "IsSeedNode": false,
                            "Id": { "Id": "node-id" },
                            "NodeDeactivationInfo": {
                                "NodeDeactivationIntent": 0,
                                "NodeDeactivationTask": [],
                                "PendingSafetyChecks": []
                            },
                            "NodeTags": []
                        }
                    },
                    {}
                ]
            }
            """);

        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement.GetProperty("results")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task NodeTypeRestart_PreservesMcpResult(StructuredOutputMode? mode)
    {
        var service = Substitute.For<IServiceFabricService>();
        service.RestartManagedClusterNodes(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>(),
            Arg.Any<UpdateType>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new RestartNodeResponse { StatusCode = 0 });
        var command = new ManagedClusterNodeTypeRestartCommand(
            NullLogger<ManagedClusterNodeTypeRestartCommand>.Instance, service, CreateSubscriptionResolver());

        using var actual = await CallToolAsync(command, "servicefabric_managedcluster_nodetype_restart", mode, new()
        {
            ["subscription"] = "sub1",
            ["resource-group"] = "rg1",
            ["cluster"] = "cluster1",
            ["node-type"] = "primary",
            ["nodes"] = new[] { "primary_0" }
        });
        using var expected = JsonDocument.Parse("""{"Response":{"statusCode":0}}""");

        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement.GetProperty("results")));
    }

    private static ISubscriptionResolver CreateSubscriptionResolver()
    {
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns(args => args[0]);
        return resolver;
    }

    private static async Task<JsonDocument> CallToolAsync(
        IBaseCommand command,
        string toolName,
        StructuredOutputMode? mode,
        Dictionary<string, object?> arguments)
    {
        Assert.Null(command.ResultTypeInfo);
        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(new Dictionary<string, CommandRegistration>
        {
            [toolName] = new(command, "servicefabric")
        });
        factory.GetServiceArea(toolName).Returns("servicefabric");
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = mode,
            DangerouslyDisableElicitation = true
        });
        await using var loader = new CommandFactoryToolLoader(
            new CommandContextAccessor(), factory, configuration, NullLogger<CommandFactoryToolLoader>.Instance);

        var tools = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        Assert.Null(Assert.Single(tools.Tools).OutputSchema);

        var result = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest(toolName, arguments), TestContext.Current.CancellationToken);
        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        var content = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        var response = JsonDocument.Parse(content.Text);
        Assert.Equal(200, response.RootElement.GetProperty("status").GetInt32());
        return response;
    }
}
