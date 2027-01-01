// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.StorageSync.Models;
using Azure.Mcp.Tools.StorageSync.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.StorageSync.Tests;

public sealed class StorageSyncToolLoadingTests()
{
    private const string CloudEndpointGet = "storagesync_cloudendpoint_get";

    [Theory]
    [InlineData(false, null, TransportTypes.StdIo)]
    [InlineData(false, StructuredOutputMode.Duplicated, TransportTypes.StdIo)]
    [InlineData(false, StructuredOutputMode.Compact, TransportTypes.StdIo)]
    [InlineData(false, StructuredOutputMode.Compact, TransportTypes.Http)]
    [InlineData(true, null, TransportTypes.StdIo)]
    [InlineData(true, StructuredOutputMode.Duplicated, TransportTypes.StdIo)]
    [InlineData(true, StructuredOutputMode.Compact, TransportTypes.StdIo)]
    [InlineData(true, StructuredOutputMode.Compact, TransportTypes.Http)]
    public async Task CloudEndpointGet_PreservesLegacyMcpOutput(bool namespaceMode, StructuredOutputMode? mode, string transport)
    {
        var storageSync = Substitute.For<IStorageSyncService>();
        storageSync.ListCloudEndpointsAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<CloudEndpointDataSchema>
            {
                new(Name: "cloud", ChangeEnumerationIntervalDays: 0)
            }));

        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns(args => args[0]);
        var setup = new StorageSyncSetup();
        var registrations = new ServiceCollection().AddLogging();
        setup.ConfigureServices(registrations);
        registrations.AddSingleton(storageSync);
        registrations.AddSingleton(resolver);
        using var services = registrations.BuildServiceProvider();

        var serverConfiguration = Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            Name = "Test Server",
            ShortName = "test",
            Version = "1.0.0",
            DisplayName = "Test Server",
            Description = "Test Server",
            RootCommandGroupName = "azmcp"
        });
        var factory = new CommandFactory(
            services, [setup], new NoopTelemetryService(), serverConfiguration, NullLogger<CommandFactory>.Instance);
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = mode,
            Transport = transport
        });
        var contextAccessor = new CommandContextAccessor();
        await using IToolLoader loader = namespaceMode
            ? new NamespaceToolLoader(contextAccessor, factory, configuration, NullLogger<NamespaceToolLoader>.Instance)
            : new CommandFactoryToolLoader(contextAccessor, factory, configuration, NullLogger<CommandFactoryToolLoader>.Instance);

        var tools = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        if (namespaceMode)
        {
            var tool = Assert.Single(tools.Tools);
            Assert.Equal("storagesync", tool.Name);
            Assert.Equal(mode is not null, tool.OutputSchema.HasValue);
        }
        else
        {
            Assert.Contains(tools.Tools, tool => tool.Name == CloudEndpointGet);
            Assert.All(tools.Tools, tool => Assert.Null(tool.OutputSchema));
        }

        var parameters = new Dictionary<string, object?>
        {
            ["subscription"] = "subscription",
            ["resource-group"] = "resource-group",
            ["name"] = "sync-service",
            ["sync-group-name"] = "sync-group"
        };
        var arguments = namespaceMode
            ? new Dictionary<string, object?>
            {
                ["command"] = CloudEndpointGet,
                ["intent"] = "List cloud endpoints",
                ["parameters"] = parameters
            }
            : parameters;
        var response = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest(namespaceMode ? "storagesync" : CloudEndpointGet, arguments),
            TestContext.Current.CancellationToken);

        Assert.False(response.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(response.Content)).Text;
        using var expected = JsonDocument.Parse("""
            {"results":[{"id":null,"name":"cloud","type":null,"storageAccountResourceId":null,"azureFileShareName":null,"storageAccountTenantId":null,"partnershipId":null,"provisioningState":null,"lastOperationName":null,"lastWorkflowId":null,"friendlyName":null,"changeEnumerationStatus":null,"changeEnumerationIntervalDays":0}]}
            """);
        if (namespaceMode && mode is not null)
        {
            Assert.NotNull(response.StructuredContent);
            var structured = response.StructuredContent.Value;
            Assert.Equal("tool-result", structured.GetProperty("kind").GetString());
            Assert.Equal(CloudEndpointGet, structured.GetProperty("command").GetString());
            Assert.True(JsonElement.DeepEquals(expected.RootElement, structured.GetProperty("result")), structured.ToString());
        }
        else
        {
            Assert.Null(response.StructuredContent);
        }

        if (namespaceMode && mode == StructuredOutputMode.Compact)
        {
            Assert.Equal("Response successful. See structuredContent for details.", text);
        }
        else
        {
            using var envelope = JsonDocument.Parse(text);
            Assert.True(JsonElement.DeepEquals(expected.RootElement, envelope.RootElement.GetProperty("results")), text);
        }
    }
}
