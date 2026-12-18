// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Fabric.Mcp.Tools.OneLake.Commands.Workspace;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Commands.Workspace;

public class OneLakeWorkspaceListCommandTests : CommandUnitTestsBase<OneLakeWorkspaceListCommand, IOneLakeService>
{
    [Fact]
    public async Task ExecuteAsync_WritesNullXmlAndWorkspaceMetadata()
    {
        Service.ListOneLakeWorkspacesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([new Fabric.Mcp.Tools.OneLake.Models.Workspace { Id = "workspace", DisplayName = "Test" }]);

        var response = await ExecuteCommandAsync();
        var result = ValidateAndDeserializeResponse(response, OneLakeJsonContext.Default.OneLakeWorkspaceListCommandResult);
        Assert.Single(result.Workspaces!);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(response.Results));
        Assert.Equal(["workspaces", "xmlResponse"], document.RootElement.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("xmlResponse").ValueKind);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("workspaces")[0].GetProperty("description").ValueKind);
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("list-workspaces", Command.Name);
        Assert.Equal("List OneLake Workspaces", Command.Title);
        Assert.True(Command.Metadata.ReadOnly);
        Assert.False(Command.Metadata.Destructive);
        Assert.True(Command.Metadata.Idempotent);
        Assert.NotNull(Command.Description);
        Assert.NotEmpty(Command.Description);
    }

    [Fact]
    public void GetCommand_ReturnsValidCommand()
    {
        Assert.Equal("list-workspaces", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Options);
    }
}
