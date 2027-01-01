// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using DataFactory.MCP.Abstractions.Interfaces;
using DataFactory.MCP.Models.Dataflow.Query;
using Fabric.Mcp.Tools.DataFactory.Commands.Dataflow;
using global::DataFactory.MCP.Handlers.Dataflow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Fabric.Mcp.Tools.DataFactory.Tests.Commands.Dataflow;

public class ExecuteQueryCommandTests
{
    private const string ToolName = "datafactory_execute-query";
    private const string WorkspaceId = "00000000-0000-0000-0000-000000000001";
    private const string DataflowId = "00000000-0000-0000-0000-000000000002";
    private const string QueryName = "Value";
    private const string Query = "let Value = 1 in Value";

    private readonly ILogger<ExecuteQueryCommand> _logger = Substitute.For<ILogger<ExecuteQueryCommand>>();
    private readonly IFabricDataflowService _dataflowService = Substitute.For<IFabricDataflowService>();
    private readonly ICommandContextAccessor _contextAccessor = Substitute.For<ICommandContextAccessor>();
    private readonly DataflowQueryHandler _handler;
    private readonly ExecuteQueryCommand _command;

    public ExecuteQueryCommandTests()
    {
        _handler = new DataflowQueryHandler(_dataflowService);
        _command = new ExecuteQueryCommand(_logger, _handler);
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("execute-query", _command.Name);
        Assert.Equal("Execute Dataflow Query", _command.Title);
        Assert.Contains("Executes an M (Power Query) expression", _command.Description);
    }

    [Fact]
    public void Metadata_HasCorrectProperties()
    {
        var metadata = _command.Metadata;
        Assert.False(metadata.ReadOnly);
        Assert.False(metadata.Idempotent);
        Assert.True(metadata.Destructive);
        Assert.True(metadata.OpenWorld);
        Assert.False(metadata.Secret);
        Assert.False(metadata.LocalRequired);
    }

    [Fact]
    public async Task RegisteredTool_AdvertisesQueryAnnotationsInNormalMode()
    {
        await using var provider = CreateServices();
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();

        var listed = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        var tool = Assert.Single(listed.Tools, static tool => tool.Name == ToolName);
        Assert.NotNull(tool.Annotations);
        Assert.False(tool.Annotations.ReadOnlyHint);
        Assert.False(tool.Annotations.IdempotentHint);
        Assert.True(tool.Annotations.DestructiveHint);
        Assert.True(tool.Annotations.OpenWorldHint);
    }

    [Fact]
    public async Task RegisteredTool_ReadOnlyListingExcludesQueryButIncludesListDataflows()
    {
        await using var provider = CreateServices(readOnly: true);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();

        var listed = await loader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.DoesNotContain(listed.Tools, static tool => tool.Name == ToolName);
        var listDataflows = Assert.Single(listed.Tools, static tool => tool.Name == "datafactory_list-dataflows");
        Assert.True(listDataflows.Annotations?.ReadOnlyHint);
    }

    [Fact]
    public async Task RegisteredTool_ReadOnlyInvocationIsRejectedBeforeDispatch()
    {
        await using var provider = CreateServices(readOnly: true);
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var server = CreateConfirmationServer();
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(CreateConfirmationResponse("accept", "accept"));

        var result = await loader.CallToolHandler(CreateRequest(server), TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Contains("read-only mode", McpTestUtilities.GetFirstText(result.Content));
        AssertNotDispatched();
        await server.DidNotReceive().SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisteredTool_RejectsClientsWithoutConfirmationBeforeDispatch()
    {
        await using var provider = CreateServices();
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities());

        var result = await loader.CallToolHandler(CreateRequest(server), TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Contains("does not support elicitation", McpTestUtilities.GetFirstText(result.Content));
        AssertNotDispatched();
        await server.DidNotReceive().SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("decline", null)]
    [InlineData("accept", "reject")]
    public async Task RegisteredTool_DeclinedConfirmationIsRejectedBeforeDispatch(string action, string? decision)
    {
        await using var provider = CreateServices();
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var server = CreateConfirmationServer();
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns(CreateConfirmationResponse(action, decision));

        var result = await loader.CallToolHandler(CreateRequest(server), TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Contains("cancelled by user", McpTestUtilities.GetFirstText(result.Content));
        AssertNotDispatched();
        await server.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(static request => request.Method == RequestMethods.ElicitationCreate), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisteredTool_DispatchesOnlyAfterAffirmativeConfirmation()
    {
        await using var provider = CreateServices();
        var loader = provider.GetRequiredService<CommandFactoryToolLoader>();
        var server = CreateConfirmationServer();
        var approval = new TaskCompletionSource<JsonRpcResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>()).Returns(approval.Task);
        // Stop at the substituted service; this test verifies dispatch ordering only.
        _dataflowService.ExecuteQueryAsync(WorkspaceId, DataflowId, Arg.Any<ExecuteDataflowQueryRequest>())
            .Returns(_ =>
            {
                Assert.True(approval.Task.IsCompletedSuccessfully);
                return Task.FromException<ExecuteDataflowQueryResponse>(new InvalidOperationException());
            });

        var invocation = loader.CallToolHandler(CreateRequest(server), TestContext.Current.CancellationToken);
        var completedBeforeApproval = invocation.IsCompleted;
        var scopeCallsBeforeApproval = _contextAccessor.ReceivedCalls().ToArray();
        var serviceCallsBeforeApproval = _dataflowService.ReceivedCalls().ToArray();
        approval.SetResult(CreateConfirmationResponse("accept", "accept"));
        var result = await invocation;

        Assert.False(completedBeforeApproval);
        Assert.Empty(scopeCallsBeforeApproval);
        Assert.Empty(serviceCallsBeforeApproval);
        Assert.True(result.IsError);
        await server.Received(1).SendRequestAsync(
            Arg.Is<JsonRpcRequest>(static request => request.Method == RequestMethods.ElicitationCreate), Arg.Any<CancellationToken>());
        _contextAccessor.Received(1).BeginScope(Arg.Any<CommandContext>());
        await _dataflowService.Received(1).ExecuteQueryAsync(
            WorkspaceId, DataflowId, Arg.Is<ExecuteDataflowQueryRequest>(static request => request.QueryName == QueryName));
        Assert.Single(_dataflowService.ReceivedCalls());
    }

    [Fact]
    public void GetCommand_ReturnsValidCommand()
    {
        var cmd = _command.GetCommand();
        Assert.Equal("execute-query", cmd.Name);
        Assert.NotNull(cmd.Description);
    }

    [Fact]
    public void CommandOptions_ContainsRequiredOptions()
    {
        var cmd = _command.GetCommand();
        Assert.NotEmpty(cmd.Options);
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new ExecuteQueryCommand(null!, _handler));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenHandlerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new ExecuteQueryCommand(_logger, null!));
    }

    private void AssertNotDispatched()
    {
        Assert.Empty(_contextAccessor.ReceivedCalls());
        Assert.Empty(_dataflowService.ReceivedCalls());
    }

    private static RequestContext<CallToolRequestParams> CreateRequest(McpServer server) =>
        McpTestUtilities.CreateToolCallRequest(new CallToolRequestParams
        {
            Name = ToolName,
            Arguments = new Dictionary<string, JsonElement>
            {
                ["workspace-id"] = JsonSerializer.SerializeToElement(WorkspaceId),
                ["dataflow-id"] = JsonSerializer.SerializeToElement(DataflowId),
                ["query-name"] = JsonSerializer.SerializeToElement(QueryName),
                ["query"] = JsonSerializer.SerializeToElement(Query)
            }
        }, server);

    private static McpServer CreateConfirmationServer()
    {
        var server = Substitute.For<McpServer>();
        server.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new() { Form = new() } });
        return server;
    }

    private static JsonRpcResponse CreateConfirmationResponse(string action, string? decision)
    {
        var result = new JsonObject { ["action"] = action };
        if (decision is not null)
        {
            result["content"] = new JsonObject { ["decision"] = decision };
        }
        return new JsonRpcResponse { Id = new RequestId(1), Result = result };
    }

    private ServiceProvider CreateServices(bool readOnly = false)
    {
        var services = new ServiceCollection();
        var setup = new DataFactoryAreaSetup();
        setup.ConfigureServices(services);
        // Keep the real area registration and command path but substitute the Fabric services.
        services.RemoveAll<IFabricDataflowService>();
        services.RemoveAll<IFabricPipelineService>();
        services.AddSingleton(_dataflowService);
        services.AddSingleton(Substitute.For<IFabricPipelineService>());
        services.AddSingleton(_command);
        services.AddSingleton(_contextAccessor);
        services.AddLogging();
        services.AddSingleton<IAreaSetup>(setup);
        services.AddSingleton(Substitute.For<ITelemetryService>());
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            RootCommandGroupName = "fabmcp",
            Name = "Fabric.Mcp.Server",
            ShortName = "fabric",
            DisplayName = "Microsoft Fabric MCP Server",
            Version = "1.0.0",
            Description = "Offline Data Factory tool test server",
            IsTelemetryEnabled = false
        }));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            Namespace = ["datafactory"],
            ReadOnly = readOnly
        }));
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleton<CommandFactoryToolLoader>();
        return services.BuildServiceProvider();
    }
}
