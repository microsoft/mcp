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

public sealed class ConfidentialLedgerResultCompatibilityTests()
{
    [Theory]
    [InlineData(null)]
    [InlineData(StructuredOutputMode.Compact)]
    [InlineData(StructuredOutputMode.Duplicated)]
    public async Task RegisteredCommands_PreserveInputSchemaAndJsonResponse(StructuredOutputMode? mode)
    {
        var service = Substitute.For<IConfidentialLedgerService>();
        service.AppendEntryAsync("ledger1", "data", null, Arg.Any<CancellationToken>())
            .Returns(new AppendEntryResult("2.199", "Committed"));
        service.GetLedgerEntryAsync("ledger1", "2.199", null, Arg.Any<CancellationToken>())
            .Returns(new LedgerEntryGetResult("ledger1", "2.199", null));
        await using var provider = CreateServices(service, mode);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var listed = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        foreach (var (name, arguments, expectedProperties, expectedInputs, requiredInputs) in new[]
        {
            ("confidentialledger_entries_append", """{"ledger":"ledger1","content":"data"}""",
                new[] { "transactionId", "state" }, new[] { "collection-id", "content", "ledger" }, new[] { "content", "ledger" }),
            ("confidentialledger_entries_get", """{"ledger":"ledger1","transaction-id":"2.199"}""",
                new[] { "ledgerName", "transactionId", "contents" }, new[] { "collection-id", "ledger", "transaction-id" }, new[] { "ledger", "transaction-id" })
        })
        {
            var tool = Assert.Single(listed.Tools, candidate => candidate.Name == name);
            Assert.False(tool.OutputSchema.HasValue);
            Assert.Equal(expectedInputs, tool.InputSchema.GetProperty("properties").EnumerateObject()
                .Select(static property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(requiredInputs, tool.InputSchema.GetProperty("required").EnumerateArray()
                .Select(static value => value.GetString()).Order(StringComparer.Ordinal));

            var result = await loader.CallToolHandler(CreateRequest(name, arguments), TestContext.Current.CancellationToken);
            Assert.False(result.IsError);
            Assert.Null(result.StructuredContent);
            using var envelope = JsonDocument.Parse(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
            var payload = envelope.RootElement.GetProperty("results");
            Assert.Equal(expectedProperties, payload.EnumerateObject().Select(static property => property.Name));
            Assert.Equal("2.199", payload.GetProperty("transactionId").GetString());
            if (name.EndsWith("_get", StringComparison.Ordinal))
            {
                Assert.Equal("ledger1", payload.GetProperty("ledgerName").GetString());
                Assert.Equal(JsonValueKind.Null, payload.GetProperty("contents").ValueKind);
            }
            else
            {
                Assert.Equal("Committed", payload.GetProperty("state").GetString());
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
