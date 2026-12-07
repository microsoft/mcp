// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands.ToolLoading;

public class RegisteredNamespaceTests()
{
    [Fact]
    public async Task ListToolsHandler_ReturnsAllRegisteredNamespaces()
    {
        var factory = CommandFactoryHelpers.CreateCommandFactory();
        await using var loader = new NamespaceToolLoader(
            new CommandContextAccessor(), factory,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
            NullLogger<NamespaceToolLoader>.Instance);

        var result = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.True(result.Tools.Count > 50, "Expected more than 50 registered tool namespaces.");
    }

    [Fact]
    public async Task InvalidAppServiceCommand_ReturnsMuchSmallerResponseThanLearn()
    {
        var factory = CommandFactoryHelpers.CreateCommandFactory();
        await using var loader = new NamespaceToolLoader(
            new CommandContextAccessor(), factory,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration()),
            NullLogger<NamespaceToolLoader>.Instance);
        var availableNames = factory.GroupCommands(["appservice"]).Keys.Order(StringComparer.Ordinal).ToArray();
        Assert.Contains("appservice_webapp_get", availableNames);
        Assert.DoesNotContain("appservice_webapp_list", availableNames);

        var error = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("appservice", new Dictionary<string, object?>
            {
                ["command"] = "appservice_webapp_list"
            }), TestContext.Current.CancellationToken);
        var learn = await loader.CallToolHandler(
            McpTestUtilities.CreateToolCallRequest("appservice", new Dictionary<string, object?> { ["learn"] = true }),
            TestContext.Current.CancellationToken);

        Assert.True(error.IsError);
        Assert.False(learn.IsError);
        var errorText = Assert.IsType<TextContentBlock>(Assert.Single(error.Content)).Text;
        Assert.Contains("appservice_webapp_list", errorText);
        Assert.All(availableNames, name => Assert.Contains(name, errorText));
        Assert.True(
            JsonSerializer.SerializeToUtf8Bytes(error, ServerJsonContext.Default.CallToolResult).Length <
            JsonSerializer.SerializeToUtf8Bytes(learn, ServerJsonContext.Default.CallToolResult).Length / 4);
    }
}
