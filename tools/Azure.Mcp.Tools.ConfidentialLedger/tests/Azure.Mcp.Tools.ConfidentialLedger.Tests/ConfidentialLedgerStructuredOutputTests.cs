// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.ConfidentialLedger.Models;
using Azure.Mcp.Tools.ConfidentialLedger.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ConfidentialLedger.Tests;

public sealed class ConfidentialLedgerStructuredOutputTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Duplicated)]
    public async Task RegisteredCommands_AdvertiseAndReturnMatchingResults(StructuredOutputMode? mode)
    {
        var service = Substitute.For<IConfidentialLedgerService>();
        service.AppendEntryAsync("ledger1", "data", null, Arg.Any<CancellationToken>())
            .Returns(new AppendEntryResult("2.199", "Committed"));
        service.GetLedgerEntryAsync("ledger1", "2.199", null, Arg.Any<CancellationToken>())
            .Returns(new LedgerEntryGetResult("ledger1", "2.199", null));
        await using var provider = CreateServices(service, mode);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var listed = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        foreach (var (name, arguments, expectedProperties) in new[]
        {
            ("confidentialledger_entries_append", """{"ledger":"ledger1","content":"data"}""", new[] { "transactionId", "state" }),
            ("confidentialledger_entries_get", """{"ledger":"ledger1","transaction-id":"2.199"}""", new[] { "ledgerName", "transactionId" })
        })
        {
            var tool = Assert.Single(listed.Tools, candidate => candidate.Name == name);
            Assert.Equal(mode.HasValue, tool.OutputSchema.HasValue);
            if (tool.OutputSchema is { } schema)
            {
                var properties = schema.GetProperty("properties");
                Assert.All(expectedProperties, property => Assert.True(properties.TryGetProperty(property, out _)));
                if (name.EndsWith("_get", StringComparison.Ordinal))
                {
                    Assert.True(properties.TryGetProperty("contents", out _));
                    if (schema.TryGetProperty("required", out var required))
                    {
                        Assert.DoesNotContain(required.EnumerateArray(), property => property.GetString() == "contents");
                    }
                }
            }

            var result = await loader.CallToolHandler(CreateRequest(name, arguments), TestContext.Current.CancellationToken);
            Assert.False(result.IsError);
            using var envelope = JsonDocument.Parse(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
            var payload = envelope.RootElement.GetProperty("results");
            Assert.Equal(expectedProperties, payload.EnumerateObject().Select(static property => property.Name));
            if (mode.HasValue)
            {
                Assert.NotNull(result.StructuredContent);
                Assert.True(JsonElement.DeepEquals(payload, result.StructuredContent.Value));
            }
            else
            {
                Assert.Null(result.StructuredContent);
            }
        }
    }

    private static ServiceProvider CreateServices(IConfidentialLedgerService service, StructuredOutputMode? mode)
    {
        var services = new ServiceCollection();
        var setup = new ConfidentialLedgerSetup();
        setup.ConfigureServices(services);
        services.AddSingleton(service);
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
            Description = "Offline Confidential Ledger test server",
            IsTelemetryEnabled = false
        }));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            Namespace = ["confidentialledger"],
            StructuredOutputMode = mode,
            Transport = TransportTypes.StdIo
        }));
        services.AddCommandContextAccessor();
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleton<CommandFactoryToolLoader>();
        return services.BuildServiceProvider();
    }

    private static RequestContext<CallToolRequestParams> CreateRequest(string name, string arguments)
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new() { Form = new() } });
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(new JsonRpcResponse
            {
                Id = new RequestId(1),
                Result = new JsonObject
                {
                    ["action"] = "accept",
                    ["content"] = new JsonObject { ["decision"] = "accept" }
                }
            });
        using var document = JsonDocument.Parse(arguments);
        return McpTestUtilities.CreateToolCallRequest(new CallToolRequestParams
        {
            Name = name,
            Arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone())
        }, server);
    }
}
