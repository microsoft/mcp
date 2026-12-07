// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Runtime;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Options;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands.ToolLoading;

public class RegisteredToolSchemaTests()
{
    private static (CommandFactoryToolLoader toolLoader, ICommandFactory commandFactory) CreateToolLoader(ServerRuntimeConfiguration? configuration = null)
    {
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var runtimeConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, runtimeConfiguration, Substitute.For<ILogger<CommandFactoryToolLoader>>());
        return (toolLoader, commandFactory);
    }

    [Fact]
    public async Task GetsToolsWithRawMcpInputOption()
    {
        var configuration = new ServerRuntimeConfiguration
        {
            Namespace = ["deploy"]  // Assuming there's a deploy service group
        };
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.NotEmpty(result.Tools);

        var tool = result.Tools.FirstOrDefault(tool =>
            tool.Name.Equals("deploy_architecture_diagram_generate", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tool);
        Assert.NotNull(tool.Name);
        Assert.NotNull(tool.Description!);
        Assert.NotNull(tool.Annotations);

        Assert.Equal(JsonValueKind.Object, tool.InputSchema.ValueKind);

        foreach (var properties in tool.InputSchema.EnumerateObject())
        {
            if (properties.NameEquals("type"))
            {
                Assert.Equal("object", properties.Value.GetString());
            }

            if (!properties.NameEquals("properties"))
            {
                continue;
            }

            var commandArguments = properties.Value.EnumerateObject().ToArray();
            Assert.Contains(commandArguments, arg => arg.Name.Equals("projectName", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(commandArguments, arg => arg.Name.Equals("services", StringComparison.OrdinalIgnoreCase) &&
                                                    arg.Value.GetProperty("type").GetString() == "array");
            var servicesArgument = commandArguments.FirstOrDefault(arg => arg.Name.Equals("services", StringComparison.OrdinalIgnoreCase));
            if (servicesArgument.Value.ValueKind != JsonValueKind.Undefined)
            {
                if (servicesArgument.Value.TryGetProperty("items", out var itemsProperty))
                {
                    if (itemsProperty.TryGetProperty("properties", out var servicesProperties))
                    {
                        var servicePropertyArgs = servicesProperties.EnumerateObject().ToArray();
                        Assert.Contains(servicePropertyArgs, prop => prop.Name.Equals("dependencies", StringComparison.OrdinalIgnoreCase) &&
                                                                    prop.Value.GetProperty("type").GetString() == "array");
                    }
                }
            }
        }
    }

    [Fact]
    public async Task ListToolsHandler_ReturnsToolWithArrayOrCollectionProperty()
    {
        // Arrange
        var (toolLoader, commandFactory) = CreateToolLoader();
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Find the appconfig_kv_set tool and print all tool names
        var appConfigSetTool = result.Tools.FirstOrDefault(t => t.Name == "appconfig_kv_set");

        // Assert
        Assert.NotNull(appConfigSetTool);
        Assert.Equal(JsonValueKind.Object, appConfigSetTool.InputSchema.ValueKind);

        // Check that the tags parameter exists and has correct structure
        var properties = appConfigSetTool.InputSchema.GetProperty("properties");
        var tagsProperty = properties.AssertProperty("tags");

        // Verify tags parameter has array type
        var typeProperty = tagsProperty.AssertProperty("type");
        Assert.Equal("array", typeProperty.GetString());

        // Verify tags parameter has items property
        var itemsProperty = tagsProperty.AssertProperty("items");
        Assert.Equal(JsonValueKind.Object, itemsProperty.ValueKind);

        // Verify items has string type
        var itemTypeProperty = itemsProperty.AssertProperty("type");
        Assert.Equal("string", itemTypeProperty.GetString());
    }

    [Fact]
    public async Task ListToolsHandler_EveryTool_ProducesValidInputSchema()
    {
        // Arrange
        var (toolLoader, commandFactory) = CreateToolLoader();
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(result.Tools);

        var visibleCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Command);

        foreach (var tool in result.Tools)
        {
            var schema = tool.InputSchema;
            Assert.Equal(JsonValueKind.Object, schema.ValueKind);

            // Raw MCP passthrough commands supply a hand-authored schema verbatim, so they
            // are not expected to follow the generated strict-object shape. Skip them.
            if (UsesRawMcpToolInput(visibleCommands[tool.Name]))
            {
                continue;
            }

            var typeProperty = schema.AssertProperty("type");
            Assert.Equal("object", typeProperty.GetString());

            var propertiesProperty = schema.AssertProperty("properties");
            Assert.Equal(JsonValueKind.Object, propertiesProperty.ValueKind);

            // OpenAI strict-mode compatibility: additionalProperties must be false.
            var additionalProperties = schema.GetProperty("additionalProperties");
            Assert.Equal(JsonValueKind.False, additionalProperties.ValueKind);

            // Every 'required' entry must reference a declared property.
            if (schema.TryGetProperty("required", out var requiredProperty))
            {
                Assert.Equal(JsonValueKind.Array, requiredProperty.ValueKind);

                foreach (var required in requiredProperty.EnumerateArray())
                {
                    var name = required.GetString();
                    Assert.False(string.IsNullOrEmpty(name),
                        $"'{tool.Name}' has an empty entry in 'required'.");
                    Assert.True(propertiesProperty.TryGetProperty(name, out _),
                        $"'{tool.Name}' requires '{name}' which is not a declared property.");
                }
            }
        }
    }

    private static bool UsesRawMcpToolInput(IBaseCommand command) =>
        command.GetCommand().Options.Any(BaseToolLoader.IsRawMcpToolInputOption);
}
