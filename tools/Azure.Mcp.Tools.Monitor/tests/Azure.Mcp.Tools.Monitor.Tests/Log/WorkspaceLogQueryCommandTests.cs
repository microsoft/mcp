// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Reflection;
using System.Text.Json.Nodes;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.Log;
using Azure.Mcp.Tools.Monitor.Services;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.Log;

public sealed class WorkspaceLogQueryCommandTests : SubscriptionCommandUnitTestsBase<WorkspaceLogQueryCommand, IMonitorService>
{
    [Fact]
    public void CommandDescriptions_ExplainKqlSafetyRestrictions()
    {
        var commandTypes = new[] { typeof(WorkspaceLogQueryCommand), typeof(ResourceLogQueryCommand) };

        foreach (var commandType in commandTypes)
        {
            var description = commandType.GetCustomAttribute<CommandMetadataAttribute>()!.Description;

            Assert.Contains("10,000 characters", description);
            Assert.Contains("tautology", description);
            Assert.Contains(".drop", description);
        }
    }

    private const string _knownSubscription = "knownSubscription";
    private const string _knownWorkspace = "knownWorkspace";
    private const string _knownResourceGroup = "knownResourceGroup";
    private const string _knownTable = "knownTable";
    private const string _knownTenant = "knownTenant";
    private const string _knownHours = "24";
    private const string _knownLimit = "100";
    private const string _knownQuery = "| limit 10";

    [Theory]
    [InlineData($"--subscription {_knownSubscription} --workspace {_knownWorkspace} --table {_knownTable} --query \"{_knownQuery}\"", true)]
    [InlineData($"--subscription {_knownSubscription} --workspace {_knownWorkspace} --table {_knownTable} --query \"{_knownQuery}\" --hours {_knownHours} --limit {_knownLimit}", true)]
    [InlineData($"--subscription {_knownSubscription}", false)]
    [InlineData("", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        if (shouldSucceed)
        {
            var mockResults = new List<JsonNode>
            {
                new JsonObject([new("TimeGenerated", "2023-01-01T12:00:00Z"), new("Message", "Test log entry")]),
                new JsonObject([new("TimeGenerated", "2023-01-01T12:01:00Z"), new("Message", "Another log entry")])
            };
            Service.QueryWorkspaceLogs(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<int?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
                .Returns(mockResults);
        }

        // Act
        var response = await ExecuteCommandAsync(args);

        // Assert
        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (shouldSucceed)
        {
            Assert.NotNull(response.Results);
            Assert.Equal("Success", response.Message);
        }
        else
        {
            Assert.Contains("required", response.Message.ToLower());
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsQueryResults()
    {
        // Arrange
        var mockResults = new List<JsonNode>
        {
            new JsonObject([new("TimeGenerated", "2023-01-01T12:00:00Z"), new("Message", "Test log entry"), new("Level", "Info")]),
            new JsonObject([new("TimeGenerated", "2023-01-01T12:01:00Z"), new("Message", "Another log entry"), new("Level", "Warning")]),
            new JsonObject([new("TimeGenerated", "2023-01-01T12:02:00Z"), new("Message", "Error occurred"), new("Level", "Error")]),
        };
        Service.QueryWorkspaceLogs(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(mockResults);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--workspace", _knownWorkspace,
            "--table", _knownTable,
            "--query", _knownQuery);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.Status);
        ValidateAndDeserializeResponse(
            response,
            MonitorJsonContext.Default.WorkspaceLogQueryCommandResult);

        // Verify the mock was called
        await Service.Received(1).QueryWorkspaceLogs(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CallsServiceWithCorrectParameters()
    {
        // Arrange
        var mockResults = new List<JsonNode> { new JsonObject([new("result", "data")]) };
        Service.QueryWorkspaceLogs(
            _knownSubscription,
            _knownWorkspace,
            _knownQuery,
            _knownTable,
            int.Parse(_knownHours),
            int.Parse(_knownLimit),
            _knownTenant,
            _knownResourceGroup,
            Arg.Any<CancellationToken>())
            .Returns(mockResults);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--workspace", _knownWorkspace,
            "--table", _knownTable,
            "--query", _knownQuery,
            "--hours", _knownHours,
            "--limit", _knownLimit,
            "--tenant", _knownTenant,
            "--resource-group", _knownResourceGroup);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).QueryWorkspaceLogs(
            _knownSubscription,
            _knownWorkspace,
            _knownQuery,
            _knownTable,
            int.Parse(_knownHours),
            int.Parse(_knownLimit),
            _knownTenant,
            _knownResourceGroup,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WithDefaultParameters_UsesExpectedDefaults()
    {
        // Arrange
        var mockResults = new List<JsonNode> { new JsonObject([new("result", "data")]) };
        Service.QueryWorkspaceLogs(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(mockResults);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--workspace", _knownWorkspace,
            "--table", _knownTable,
            "--query", _knownQuery);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).QueryWorkspaceLogs(
            _knownSubscription,
            _knownWorkspace,
            _knownQuery,
            _knownTable,
            Arg.Any<int?>(), // Default hours
            Arg.Any<int?>(), // Default limit
            Arg.Any<string>(),
            Arg.Is<string?>(rg => rg == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_AcceptsResourceGroupAndTableNameAlias_WithoutTable()
    {
        // Arrange
        const string kql = "AppTraces | take 10";
        var mockResults = new List<JsonNode> { new JsonObject([new("result", "data")]) };
        Service.QueryWorkspaceLogs(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(mockResults);

        // Act
        var withoutTable = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--resource-group", _knownResourceGroup,
            "--workspace", _knownWorkspace,
            "--query", kql);
        var withAlias = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--workspace", _knownWorkspace,
            "--table-name", _knownTable,
            "--query", kql);

        // Assert
        Assert.Equal(HttpStatusCode.OK, withoutTable.Status);
        Assert.Equal(HttpStatusCode.OK, withAlias.Status);
        await Service.Received(1).QueryWorkspaceLogs(
            _knownSubscription,
            _knownWorkspace,
            kql,
            Arg.Is<string?>(t => t == null),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Is(_knownResourceGroup),
            Arg.Any<CancellationToken>());
        await Service.Received(1).QueryWorkspaceLogs(
            _knownSubscription,
            _knownWorkspace,
            kql,
            Arg.Is(_knownTable),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Is<string?>(rg => rg == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        Service.QueryWorkspaceLogs(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int?>(),
            Arg.Any<int?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", _knownSubscription,
            "--workspace", _knownWorkspace,
            "--table", _knownTable,
            "--query", _knownQuery);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }
}
