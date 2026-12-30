// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Commands.Blob.Container;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Services;
using Microsoft.Mcp.Core.Options;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Storage.Tests.Blob.Container;

public class ContainerGetCommandTests : CommandUnitTestsBase<ContainerGetCommand, IStorageService>
{
    [Fact]
    public async Task ExecuteAsync_NoParameters_ReturnsContainers()
    {
        // Arrange
        var account = "testaccount";
        var expectedContainers = new List<ContainerInfo>(
        [
            new("container", DateTimeOffset.UtcNow, null, new Dictionary<string, string>(), null, null, null, null, false, false, null, null, false),
            new("container2", DateTimeOffset.UtcNow, null, new Dictionary<string, string>(), null, null, null, null, false, false, null, null, false)
        ]);

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns((expectedContainers, null));

        // Act
        var response = await ExecuteCommandAsync("--account", account);

        // Assert
        var result = ValidateAndDeserializeResponse(response, StorageJsonContext.Default.ContainerGetCommandResult);

        Assert.NotNull(result.Containers);
        Assert.Equal(expectedContainers.Count, result.Containers.Count);
        Assert.Equal(expectedContainers.Select(a => a.Name), result.Containers.Select(a => a.Name));
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoContainers()
    {
        // Arrange
        var account = "testaccount";

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(([], null));

        // Act
        var response = await ExecuteCommandAsync("--account", account);

        // Assert
        var result = ValidateAndDeserializeResponse(response, StorageJsonContext.Default.ContainerGetCommandResult);

        Assert.Empty(result.Containers);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesException()
    {
        // Arrange
        var expectedError = "Test error";
        var account = "testaccount";

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception(expectedError));

        // Act
        var response = await ExecuteCommandAsync("--account", account);

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.StartsWith(expectedError, response.Message);
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
        Assert.DoesNotContain("--subscription", CommandDefinition.Options.Select(option => option.Name));
        var cursor = Assert.Single(CommandDefinition.Options, option => option.Name == "--cursor");
        Assert.Equal(ICursorOption.CursorDescription, cursor.Description);
    }

    [Theory]
    [InlineData("--account mystorageaccount", true)]
    [InlineData("--account mystorageaccount --container container", true)]
    [InlineData("--account mystorageaccount --container container --prefix prefix", true)]
    [InlineData("", false)] // Missing account
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            var expectedContainers = new List<ContainerInfo>(
            [
                new("container", DateTimeOffset.UtcNow, null, new Dictionary<string, string>(), null, null, null, null, false, false, null, null, false)
            ]);

            Service.GetContainerDetails(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
                .Returns((expectedContainers, null));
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
            Assert.Contains("required", response.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsContainerDetails_WhenContainerExists()
    {
        // Arrange
        var account = "mystorageaccount";
        var container = "container123";
        var expected = new ContainerInfo(container, DateTimeOffset.UtcNow, "etag123", new Dictionary<string, string>(),
            "unlocked", "available", null, "private", false, false, null, null, false);

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is(container),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(([expected], null));

        // Act
        var response = await ExecuteCommandAsync(
            "--account", account,
            "--container", container);

        // Assert
        var result = ValidateAndDeserializeResponse(response, StorageJsonContext.Default.ContainerGetCommandResult);

        Assert.Single(result.Containers);

        Assert.Equal(expected.Name, result.Containers[0].Name);
        Assert.Equal(expected.LastModified, result.Containers[0].LastModified);
        Assert.Equal(expected.ETag, result.Containers[0].ETag);
    }

    [Fact]
    public async Task ExecuteAsync_DefaultValues_AreRetainedAndNullsAreOmitted()
    {
        Service.GetContainerDetails(
            "account", "container", Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(([new ContainerInfo("container", default, null, new Dictionary<string, string>(),
                null, null, null, null, false, null, null, 0, false)], null));

        var response = await ExecuteCommandAsync("--account", "account", "--container", "container");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        var payload = JsonSerializer.SerializeToElement(response.Results);
        var container = Assert.Single(payload.GetProperty("containers").EnumerateArray());
        Assert.Equal(default, container.GetProperty("lastModified").GetDateTimeOffset());
        Assert.False(container.GetProperty("hasImmutableStorageWithVersioning").GetBoolean());
        Assert.False(container.GetProperty("hasImmutabilityPolicy").GetBoolean());
        Assert.Equal(0, container.GetProperty("remainingRetentionDays").GetInt32());
        Assert.False(container.TryGetProperty("eTag", out _));
        Assert.False(payload.TryGetProperty("nextCursor", out _));
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        var account = "mystorageaccount";
        var container = "container123";

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is(container),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync(
            "--account", account,
            "--container", container);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesNotFound()
    {
        // Arrange
        var account = "mystorageaccount";
        var container = "notfound";

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is(container),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.NotFound, "Container not found"));

        // Act
        var response = await ExecuteCommandAsync(
            "--account", account,
            "--container", container);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("Storage account or container not found", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesAuthorizationFailure()
    {
        // Arrange
        var account = "mystorageaccount";
        var container = "container123";

        Service.GetContainerDetails(
            Arg.Is(account),
            Arg.Is(container),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.Forbidden, "Authorization failed"));

        // Act
        var response = await ExecuteCommandAsync(
            "--account", account,
            "--container", container);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
        Assert.Contains("Authorization failed", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_BindsCursorToContainerListingArguments()
    {
        const string marker = " next+/=% token ";
        Service.GetContainerDetails("testaccount", null, "prefix", null, "tenant", Arg.Any<CancellationToken>())
            .Returns(([], marker));
        Service.GetContainerDetails("testaccount", null, "prefix", marker, "tenant", Arg.Any<CancellationToken>())
            .Returns(([], null));
        string[] args = ["--account", "testaccount", "--tenant", "tenant"];

        var first = await ExecuteCommandAsync([.. args, "--prefix", "prefix"]);
        var result = ValidateAndDeserializeResponse(first, StorageJsonContext.Default.ContainerGetCommandResult);
        Assert.Empty(result.Containers);
        Assert.NotNull(result.NextCursor);
        Assert.NotEqual(marker, result.NextCursor);

        var final = await ExecuteCommandAsync([.. args, "--prefix", "prefix", "--cursor", result.NextCursor]);
        var finalResult = ValidateAndDeserializeResponse(final, StorageJsonContext.Default.ContainerGetCommandResult);
        var payload = JsonSerializer.SerializeToElement(finalResult, StorageJsonContext.Default.ContainerGetCommandResult);
        Assert.False(payload.TryGetProperty("nextCursor", out _));
        await Service.Received(1).GetContainerDetails(
            "testaccount", null, "prefix", marker, "tenant", Arg.Any<CancellationToken>());

        Service.ClearReceivedCalls();
        var mismatch = await ExecuteCommandAsync([.. args, "--cursor", result.NextCursor]);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.Status);
        Assert.Contains("does not match the original request", mismatch.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_RejectsCursorWithSpecificContainer()
    {
        var response = await ExecuteCommandAsync(
            "--account", "testaccount", "--container", "container", "--cursor", "opaque");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--cursor cannot be used with --container", response.Message);
        await Service.DidNotReceiveWithAnyArgs().GetContainerDetails(
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }
}
