// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Fabric.Mcp.Tools.OneLake.Commands.File;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Commands.File;

public class FileWriteCommandTests : CommandUnitTestsBase<FileWriteCommand, IOneLakeService>
{
    public FileWriteCommandTests()
    {
        Services.Configure<ServerRuntimeConfiguration>(configuration => configuration.Transport = TransportTypes.StdIo);
        Services.AddSingleton<OneLakeLocalFileInputPolicy>();
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.False(Command.Metadata.ReadOnly);
        Assert.True(Command.Metadata.Destructive);
        Assert.NotNull(Command.Description);
        Assert.NotEmpty(Command.Description);
    }

    [Fact]
    public void GetCommand_ReturnsValidCommand()
    {
        Assert.Equal("write", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Options);
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new FileWriteCommand(null!, Service, ServiceProvider.GetRequiredService<OneLakeLocalFileInputPolicy>()));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenOneLakeServiceIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new FileWriteCommand(Logger, null!, ServiceProvider.GetRequiredService<OneLakeLocalFileInputPolicy>()));
    }

    [Fact]
    public void Metadata_HasCorrectProperties()
    {
        var metadata = Command.Metadata;

        Assert.True(metadata.Destructive);
        Assert.False(metadata.Idempotent);
        Assert.False(metadata.LocalRequired);
        Assert.False(metadata.OpenWorld);
        Assert.False(metadata.ReadOnly);
        Assert.False(metadata.Secret);
    }

    [Theory]
    [InlineData("--workspace-id test-workspace --item-id test-item", "test-workspace", "test-item")]
    [InlineData("--workspace \"Analytics Workspace\" --item \"Sales Lakehouse\"", "Analytics Workspace", "Sales Lakehouse")]
    public async Task ExecuteAsync_WritesFileWithContentSuccessfully(string identifierArgs, string expectedWorkspace, string expectedItem)
    {
        // Arrange
        var filePath = "test/file.txt";
        var content = "Hello, OneLake!";

        Service.WriteFileAsync(
            expectedWorkspace,
            expectedItem,
            filePath,
            Arg.Any<Stream>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        var response = await ExecuteCommandAsync($"{identifierArgs} --file-path {filePath} --content \"{content}\"");

        // Assert
        Assert.NotNull(response.Results);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).WriteFileAsync(
            expectedWorkspace,
            expectedItem,
            filePath,
            Arg.Any<Stream>(),
            false,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WritesFileWithOverwriteFlag()
    {
        // Arrange
        var workspaceId = "test-workspace";
        var itemId = "test-item";
        var filePath = "test/file.txt";
        var content = "Hello, OneLake!";

        Service.WriteFileAsync(
            workspaceId,
            itemId,
            filePath,
            Arg.Any<Stream>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        var response = await ExecuteCommandAsync(
            "--workspace-id", workspaceId,
            "--item-id", itemId,
            "--file-path", filePath,
            "--content", content,
            "--overwrite");

        // Assert
        Assert.NotNull(response.Results);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).WriteFileAsync(
            workspaceId,
            itemId,
            filePath,
            Arg.Any<Stream>(),
            true,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceException()
    {
        // Arrange
        var workspaceId = "test-workspace";
        var itemId = "test-item";
        var filePath = "test/file.txt";
        var content = "Hello, OneLake!";

        Service.WriteFileAsync(
            workspaceId,
            itemId,
            filePath,
            Arg.Any<Stream>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Service error"));

        // Act
        var response = await ExecuteCommandAsync(
            "--workspace-id", workspaceId,
            "--item-id", itemId,
            "--file-path", filePath,
            "--content", content);

        // Assert
        Assert.NotEqual(HttpStatusCode.OK, response.Status);
        await Service.Received(1).WriteFileAsync(
            workspaceId,
            itemId,
            filePath,
            Arg.Any<Stream>(),
            false,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ThrowsArgumentException_WhenNoContentProvided()
    {
        // Arrange
        var workspaceId = "test-workspace";
        var itemId = "test-item";
        var filePath = "test/file.txt";

        // Act
        var response = await ExecuteCommandAsync(
            "--workspace-id", workspaceId,
            "--item-id", itemId,
            "--file-path", filePath);

        // Assert
        Assert.NotEqual(HttpStatusCode.OK, response.Status);
        await Service.DidNotReceive().WriteFileAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Stream>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(TransportTypes.StdIo)]
    [InlineData(TransportTypes.Http)]
    public async Task ExecuteAsync_WritesInlineContentOverSupportedTransports(string transport)
    {
        Services.Configure<ServerRuntimeConfiguration>(configuration => configuration.Transport = transport);
        const string content = "Hello OneLake";
        string? writtenContent = null;
        Service.WriteFileAsync("workspace", "item", "Files/inline.txt", Arg.Any<Stream>(), true, Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                using var reader = new StreamReader(call.ArgAt<Stream>(3), leaveOpen: true);
                writtenContent = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
            });

        var response = await ExecuteCommandAsync(
            "--workspace-id", "workspace", "--item-id", "item",
            "--file-path", "Files/inline.txt", "--content", content, "--overwrite");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal(content, writtenContent);
        await Service.Received(1).WriteFileAsync(
            "workspace", "item", "Files/inline.txt", Arg.Any<Stream>(), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WritesLocalFileOverStdio()
    {
        var localPath = Path.GetTempFileName();
        const string content = "local file content";
        string? writtenContent = null;
        try
        {
            await System.IO.File.WriteAllTextAsync(localPath, content, TestContext.Current.CancellationToken);
            Service.WriteFileAsync("workspace", "item", "Files/local.txt", Arg.Any<Stream>(), true, Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    using var reader = new StreamReader(call.ArgAt<Stream>(3), leaveOpen: true);
                    writtenContent = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
                });

            var response = await ExecuteCommandAsync(
                "--workspace-id", "workspace", "--item-id", "item",
                "--file-path", "Files/local.txt", "--local-file-path", localPath, "--overwrite");

            var result = ValidateAndDeserializeResponse(response, OneLakeJsonContext.Default.FileWriteCommandResult);
            Assert.Equal(content, writtenContent);
            Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(content), result.ContentLength);
        }
        finally
        {
            System.IO.File.Delete(localPath);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_RejectsBothSourcesBeforeCheckingLocalFile(bool bypassValidation)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var options = new FileWriteOptions
        {
            WorkspaceId = "workspace",
            ItemId = "item",
            FilePath = "Files/upload.txt",
            LocalFilePath = path,
            Content = "inline",
        };

        var response = bypassValidation
            ? await Command.ExecuteAsync(Context, options, TestContext.Current.CancellationToken)
            : await ExecuteCommandAsync("--workspace-id", options.WorkspaceId, "--item-id", options.ItemId,
                "--file-path", options.FilePath, "--local-file-path", path, "--content", options.Content);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Provide only one content source", response.Message);
        Assert.DoesNotContain(path, response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task ExecuteAsync_RejectsHttpLocalFiles(bool fileExists, bool includeContent, bool bypassValidation)
    {
        Services.Configure<ServerRuntimeConfiguration>(configuration => configuration.Transport = TransportTypes.Http);
        var localPath = Path.Combine(Path.GetTempPath(), $"onelake-write-{Guid.NewGuid():N}.txt");
        try
        {
            if (fileExists)
            {
                await System.IO.File.WriteAllTextAsync(localPath, "test content", TestContext.Current.CancellationToken);
            }

            var options = new FileWriteOptions
            {
                WorkspaceId = "workspace",
                ItemId = "item",
                FilePath = "Files/upload.txt",
                LocalFilePath = localPath,
                Content = includeContent ? "inline content" : null,
            };
            var args = new List<string>
            {
                "--workspace-id", options.WorkspaceId, "--item-id", options.ItemId,
                "--file-path", options.FilePath, "--local-file-path", localPath,
            };
            if (includeContent)
            {
                args.AddRange(["--content", options.Content!]);
            }

            var response = bypassValidation
                ? await Command.ExecuteAsync(Context, options, TestContext.Current.CancellationToken)
                : await ExecuteCommandAsync(args.ToArray());

            Assert.Equal(HttpStatusCode.BadRequest, response.Status);
            Assert.Contains("The --local-file-path option is only supported with the stdio transport.", response.Message);
            Assert.DoesNotContain(localPath, response.Message);
            Assert.Empty(Service.ReceivedCalls());
        }
        finally
        {
            if (fileExists)
            {
                System.IO.File.Delete(localPath);
            }
        }
    }

    [Theory]
    [InlineData("../../secret.txt")]
    [InlineData("Files/../../other-item/data")]
    [InlineData("../credentials.env")]
    public async Task ExecuteAsync_RejectsTraversalPath_ReturnsErrorResponse(string traversalPath)
    {
        Service.WriteFileAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Is<string>(p => p.Contains("..", StringComparison.Ordinal)),
            Arg.Any<Stream>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new ArgumentException("Path cannot contain directory traversal sequences.", "filePath"));

        var response = await ExecuteCommandAsync(
            "--workspace-id", "workspace",
            "--item-id", "item",
            "--file-path", traversalPath,
            "--content", "data");

        Assert.NotEqual(HttpStatusCode.OK, response.Status);
    }
}
