// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Workbooks.Models;
using Azure.Mcp.Tools.Workbooks.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Workbooks.Tests;

public class WorkbooksOutputTests()
{
    private const string WorkbookId = "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Insights/workbooks/test";
    private const string SerializedData = """{"PascalCase":null,"items":[]}""";

    [Theory]
    [InlineData("create", null)]
    [InlineData("create", StructuredOutputMode.Compact)]
    [InlineData("create", StructuredOutputMode.Duplicated)]
    [InlineData("update", null)]
    [InlineData("update", StructuredOutputMode.Compact)]
    [InlineData("update", StructuredOutputMode.Duplicated)]
    [InlineData("list", null)]
    [InlineData("list", StructuredOutputMode.Compact)]
    [InlineData("list", StructuredOutputMode.Duplicated)]
    [InlineData("show", null)]
    [InlineData("show", StructuredOutputMode.Compact)]
    [InlineData("show", StructuredOutputMode.Duplicated)]
    [InlineData("delete", null)]
    [InlineData("delete", StructuredOutputMode.Compact)]
    [InlineData("delete", StructuredOutputMode.Duplicated)]
    public async Task ToolOutput_UsesCamelCaseAndOmitsNulls(string operation, StructuredOutputMode? mode)
    {
        var workbook = new WorkbookInfo(WorkbookId, "Test", null, null, null, null, "", SerializedData, null, null, null, null);
        var error = new WorkbookError("missing", 404, "Not found");
        var service = Substitute.For<IWorkbooksService>();
        service.CreateWorkbookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(workbook);
        service.UpdateWorkbookAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(workbook);
        service.ListWorkbooksAsync(Arg.Any<IReadOnlyList<string>?>(), Arg.Any<IReadOnlyList<string>?>(),
            Arg.Any<WorkbookFilters?>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<OutputFormat>(),
            Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new WorkbookListResult([workbook], null, null));
        service.GetWorkbooksAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>()).Returns(new WorkbookBatchResult([workbook], [error]));
        service.DeleteWorkbooksAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>()).Returns(new WorkbookDeleteBatchResult([WorkbookId], [error]));
        await using var provider = CreateServices(service, mode);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var toolName = $"workbooks_{operation}";
        var listed = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);
        var tool = Assert.Single(listed.Tools, tool => tool.Name == toolName);
        var arguments = operation switch
        {
            "create" => new Dictionary<string, object?>
            {
                ["subscription"] = "sub",
                ["resource-group"] = "rg",
                ["display-name"] = "Test",
                ["serialized-content"] = SerializedData
            },
            "update" => new Dictionary<string, object?> { ["workbook-id"] = WorkbookId, ["display-name"] = "Test" },
            "list" => new Dictionary<string, object?> { ["subscription"] = "sub" },
            _ => new Dictionary<string, object?> { ["workbook-ids"] = new[] { WorkbookId, "missing" } }
        };
        var result = await loader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(toolName, arguments),
            TestContext.Current.CancellationToken);
        Assert.False(result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Equal(mode.HasValue, tool.OutputSchema.HasValue);
        Assert.Equal(mode.HasValue, result.StructuredContent.HasValue);
        JsonElement payload;
        if (mode is null)
        {
            using var envelope = JsonDocument.Parse(text);
            payload = envelope.RootElement.GetProperty("results").Clone();
        }
        else
        {
            payload = result.StructuredContent!.Value;
        }
        var expectedProperties = operation switch
        {
            "create" or "update" => new[] { "workbook" },
            "list" => ["returned", "workbooks"],
            "show" => ["errors", "workbooks"],
            _ => ["errors", "succeeded"]
        };
        Assert.Equal(expectedProperties, payload.EnumerateObject().Select(property => property.Name).Order());
        if (mode == StructuredOutputMode.Duplicated)
        {
            using var envelope = JsonDocument.Parse(text);
            Assert.True(JsonElement.DeepEquals(envelope.RootElement.GetProperty("results"), payload));
        }

        JsonElement? schemaProperties = tool.OutputSchema?.GetProperty("properties");
        if (schemaProperties is { } properties)
        {
            Assert.Equal(
                operation == "list" ? ["returned", "totalCount", "workbooks"] : expectedProperties,
                properties.EnumerateObject().Select(property => property.Name).Order());
            if (operation == "list")
            {
                Assert.DoesNotContain("totalCount", tool.OutputSchema!.Value.GetProperty("required")
                    .EnumerateArray().Select(property => property.GetString()));
            }
        }

        if (operation == "delete")
        {
            Assert.Equal(WorkbookId, Assert.Single(payload.GetProperty("succeeded").EnumerateArray()).GetString());
        }
        else
        {
            var workbookProperty = operation is "create" or "update" ? "workbook" : "workbooks";
            var actualWorkbook = workbookProperty == "workbook"
                ? payload.GetProperty(workbookProperty)
                : Assert.Single(payload.GetProperty(workbookProperty).EnumerateArray());
            Assert.Equal(["displayName", "serializedData", "tags", "workbookId"],
                actualWorkbook.EnumerateObject().Select(property => property.Name).Order());
            Assert.Equal(WorkbookId, actualWorkbook.GetProperty("workbookId").GetString());
            Assert.Equal("", actualWorkbook.GetProperty("tags").GetString());
            Assert.Equal(SerializedData, actualWorkbook.GetProperty("serializedData").GetString());
            if (schemaProperties is { } nestedProperties)
            {
                var workbookSchema = nestedProperties.GetProperty(workbookProperty);
                if (workbookProperty == "workbooks")
                {
                    workbookSchema = workbookSchema.GetProperty("items");
                }
                Assert.True(workbookSchema.GetProperty("properties").TryGetProperty("workbookId", out _));
                Assert.True(workbookSchema.GetProperty("properties").TryGetProperty("serializedData", out _));
                Assert.False(workbookSchema.GetProperty("properties").TryGetProperty("WorkbookId", out _));
                Assert.DoesNotContain("description", workbookSchema.GetProperty("required")
                    .EnumerateArray().Select(property => property.GetString()));
            }
        }

        if (operation is "show" or "delete")
        {
            var actualError = Assert.Single(payload.GetProperty("errors").EnumerateArray());
            Assert.Equal(["message", "statusCode", "workbookId"],
                actualError.EnumerateObject().Select(property => property.Name).Order());
            Assert.Equal(404, actualError.GetProperty("statusCode").GetInt32());
        }
        if (operation == "create")
        {
            await service.Received(1).CreateWorkbookAsync("sub", "rg", "Test", SerializedData, "azure monitor",
                Arg.Any<string?>(), Arg.Any<CancellationToken>());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task ListOutput_RetainsEmptyArraysAndZeroCounts(int? totalCount)
    {
        var service = Substitute.For<IWorkbooksService>();
        service.ListWorkbooksAsync(Arg.Any<IReadOnlyList<string>?>(), Arg.Any<IReadOnlyList<string>?>(),
            Arg.Any<WorkbookFilters?>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<OutputFormat>(),
            Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new WorkbookListResult([], totalCount, null));
        await using var provider = CreateServices(service, StructuredOutputMode.Duplicated);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var result = await loader.CallToolHandler(McpTestUtilities.CreateToolCallRequest("workbooks_list",
            new Dictionary<string, object?> { ["subscription"] = "sub" }), TestContext.Current.CancellationToken);
        Assert.False(result.IsError);
        var payload = result.StructuredContent!.Value;
        Assert.Empty(payload.GetProperty("workbooks").EnumerateArray());
        Assert.Equal(0, payload.GetProperty("returned").GetInt32());
        Assert.Equal(totalCount.HasValue, payload.TryGetProperty("totalCount", out var count));
        if (totalCount.HasValue)
        {
            Assert.Equal(0, count.GetInt32());
        }
    }

    private static ServiceProvider CreateServices(IWorkbooksService service, StructuredOutputMode? mode)
    {
        var services = new ServiceCollection();
        var setup = new WorkbooksSetup();
        setup.ConfigureServices(services);
        services.AddSingleton(service);
        var resolver = Substitute.For<ISubscriptionResolver>();
        resolver.ResolveSubscription(Arg.Any<string?>()).Returns(args => args[0]);
        services.AddSingleton(resolver);
        services.AddLogging();
        services.AddEndpointValidation();
        services.AddSingleton<IAreaSetup>(setup);
        services.AddSingleton(Substitute.For<ITelemetryService>());
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            RootCommandGroupName = "azmcp",
            Name = "Azure.Mcp.Server",
            ShortName = "azure",
            DisplayName = "Azure MCP Server",
            Version = "1.0.0",
            Description = "Workbooks output test server",
            IsTelemetryEnabled = false
        }));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            Namespace = ["workbooks"],
            StructuredOutputMode = mode,
            DangerouslyDisableElicitation = true
        }));
        services.AddCommandContextAccessor();
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleton<CommandFactoryToolLoader>();
        return services.BuildServiceProvider();
    }
}
