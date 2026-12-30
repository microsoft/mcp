// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Adme.Models;
using Azure.Mcp.Tools.Adme.Models.Search;
using Azure.Mcp.Tools.Adme.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Adme.Tests;

public sealed class AdmeToolSerializationCompatibilityTests()
{
    private const string ExpectedSearchResult =
        """{"result":{"results":[{"OriginalName":null,"Enabled":false,"Count":0}],"totalCount":0,"aggregations":[{"key":null,"count":0}],"phraseSuggestions":null},"correlationId":null}""";

    [Theory]
    [InlineData(null, TransportTypes.StdIo)]
    [InlineData(StructuredOutputMode.Compact, TransportTypes.StdIo)]
    [InlineData(StructuredOutputMode.Duplicated, TransportTypes.StdIo)]
    [InlineData(null, TransportTypes.Http)]
    [InlineData(StructuredOutputMode.Compact, TransportTypes.Http)]
    [InlineData(StructuredOutputMode.Duplicated, TransportTypes.Http)]
    public async Task RegisteredTools_PreserveTextOnlyResults(StructuredOutputMode? mode, string transport)
    {
        using var record = JsonDocument.Parse("""{"OriginalName":null,"Enabled":false,"Count":0}""");
        await using var provider = CreateServices(record.RootElement, mode, transport);

        var registrations = provider.GetRequiredService<ICommandFactory>().GroupCommands(["adme"]);
        Assert.Equal(8, registrations.Count);
        Assert.All(registrations.Values, registration => Assert.Null(registration.Command.ResultTypeInfo));

        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var tools = await loader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        Assert.Equal(8, tools.Tools.Count);
        Assert.Contains(tools.Tools, tool => tool.Name == "adme_search");
        Assert.All(tools.Tools, tool => Assert.Null(tool.OutputSchema));

        var result = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("adme_search", SearchParameters()), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        AssertTextContainsOriginalResult(text);
    }

    [Theory]
    [InlineData(null, TransportTypes.StdIo)]
    [InlineData(StructuredOutputMode.Compact, TransportTypes.Http)]
    [InlineData(StructuredOutputMode.Duplicated, TransportTypes.StdIo)]
    public async Task ProxyTools_PreserveOriginalResultModes(StructuredOutputMode? mode, string transport)
    {
        using var record = JsonDocument.Parse("""{"OriginalName":null,"Enabled":false,"Count":0}""");
        await using var provider = CreateServices(record.RootElement, mode, transport);

        var namespaceLoader = provider.GetRequiredService<NamespaceToolLoader>();
        var namespaceTools = await namespaceLoader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        var namespaceTool = Assert.Single(namespaceTools.Tools);
        Assert.Equal("adme", namespaceTool.Name);
        Assert.Equal(mode.HasValue, namespaceTool.OutputSchema.HasValue);

        var namespaceResult = await namespaceLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("adme", new Dictionary<string, object?>
            {
                ["command"] = "adme_search",
                ["parameters"] = SearchParameters(),
            }), TestContext.Current.CancellationToken);
        Assert.False(namespaceResult.IsError);
        var namespaceText = Assert.IsType<TextContentBlock>(Assert.Single(namespaceResult.Content)).Text;
        if (mode is null)
        {
            Assert.Null(namespaceResult.StructuredContent);
        }
        else
        {
            Assert.NotNull(namespaceResult.StructuredContent);
            var structured = namespaceResult.StructuredContent.Value;
            Assert.Equal("tool-result", structured.GetProperty("kind").GetString());
            Assert.Equal("adme_search", structured.GetProperty("command").GetString());
            Assert.Equal(ExpectedSearchResult, structured.GetProperty("result").GetRawText());
        }

        if (mode == StructuredOutputMode.Compact)
        {
            Assert.Equal("Response successful. See structuredContent for details.", namespaceText);
        }
        else
        {
            AssertTextContainsOriginalResult(namespaceText);
        }

        var singleLoader = provider.GetRequiredService<SingleProxyToolLoader>();
        var singleTools = await singleLoader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        var singleTool = Assert.Single(singleTools.Tools);
        Assert.Equal("azure", singleTool.Name);
        Assert.Equal(mode.HasValue, singleTool.OutputSchema.HasValue);
        var singleResult = await singleLoader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("azure", new Dictionary<string, object?>
            {
                ["tool"] = "adme",
                ["command"] = "adme_search",
                ["parameters"] = SearchParameters(),
            }), TestContext.Current.CancellationToken);
        Assert.False(singleResult.IsError);
        Assert.Null(singleResult.StructuredContent);
        AssertTextContainsOriginalResult(Assert.IsType<TextContentBlock>(Assert.Single(singleResult.Content)).Text);
    }

    private static ServiceProvider CreateServices(JsonElement record, StructuredOutputMode? mode, string transport)
    {
        var searchService = Substitute.For<ISearchService>();
        searchService.QueryAsync(
                TestConstants.Endpoint, TestConstants.DataPartition, Arg.Any<SearchQueryRequest>(),
                null, null, Arg.Any<CancellationToken>())
            .Returns(new AdmeResponse<SearchQueryResponse>(
                new SearchQueryResponse
                {
                    Results = [record],
                    TotalCount = 0,
                    Aggregations = [new SearchAggregation()],
                },
                null));

        var services = new ServiceCollection();
        var setup = new AdmeSetup();
        setup.ConfigureServices(services);
        services.AddSingleton(searchService);
        services.AddSingleton(Substitute.For<IEndpointValidator>());
        services.AddSingleton(Substitute.For<IAzureService>());
        services.AddLogging();
        services.AddSingleton<IAreaSetup>(setup);
        services.AddSingleton(Substitute.For<ITelemetryService>());
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            RootCommandGroupName = "azmcp",
            Name = "Azure.Mcp.Server",
            ShortName = "azure",
            DisplayName = "Azure MCP Server",
            Version = "1.0.0",
            Description = "ADME serialization compatibility tests",
            IsTelemetryEnabled = false,
        }));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            Namespace = ["adme"],
            StructuredOutputMode = mode,
            Transport = transport,
        }));
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleton<CommandFactoryToolLoader>();
        services.AddSingleton<NamespaceToolLoader>();
        services.AddSingleton<SingleProxyToolLoader>();
        services.AddSingleton<ICommandContextAccessor, CommandContextAccessor>();
        return services.BuildServiceProvider();
    }

    private static Dictionary<string, object?> SearchParameters() => new()
    {
        ["endpoint"] = TestConstants.Endpoint,
        ["data-partition"] = TestConstants.DataPartition,
        ["kind"] = new[] { TestConstants.WellKind },
    };

    private static void AssertTextContainsOriginalResult(string text)
    {
        using var response = JsonDocument.Parse(text);
        Assert.Equal(ExpectedSearchResult, response.RootElement.GetProperty("results").GetRawText());
    }
}
