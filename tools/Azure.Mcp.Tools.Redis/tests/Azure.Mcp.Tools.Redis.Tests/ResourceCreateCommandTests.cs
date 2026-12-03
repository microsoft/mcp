// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Redis.Commands;
using Azure.Mcp.Tools.Redis.Models;
using Azure.Mcp.Tools.Redis.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Redis.Tests;

public class ResourceCreateCommandTests : SubscriptionCommandUnitTestsBase<ResourceCreateCommand, IRedisService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        var command = Command.GetCommand();
        Assert.Equal("create", command.Name);
        Assert.NotNull(command.Description);
        Assert.NotEmpty(command.Description);
        Assert.Null(Command.ResultTypeInfo);
    }

    [Theory]
    [InlineData("--subscription sub123 --resource-group test-rg --resource test-redis --location eastus", true)]
    [InlineData("--resource-group test-rg --resource test-redis --location eastus", false)]
    [InlineData("--subscription sub123 --resource test-redis --location eastus", false)]
    [InlineData("--subscription sub123 --resource-group test-rg --location eastus", false)]
    [InlineData("--subscription sub123 --resource-group test-rg --resource test-redis", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.CreateResourceAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<bool?>(),
                Arg.Any<string[]?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
                .Returns(new Resource { Name = "test-redis" });
        }

        var response = await ExecuteCommandAsync(args);

        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_CreatesResource_WithBasicParameters()
    {
        // Arrange
        var expectedResource = new Resource
        {
            Name = "test-redis",
            Type = "AzureManagedRedis",
            ResourceGroupName = "test-rg",
            SubscriptionId = "sub123",
            Location = "eastus",
            Sku = "Balanced_B0",
            Status = "Creating"
        };

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis",
            "eastus",
            "Balanced_B0",
            false,
            false,
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .Returns(expectedResource);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis",
            "--location", "eastus",
            "--sku", "Balanced_B0");

        // Assert
        var result = ValidateAndDeserializeResponse(response, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.Equal("test-redis", result.Resource.Name);
        Assert.Equal("AzureManagedRedis", result.Resource.Type);
        Assert.Equal("test-rg", result.Resource.ResourceGroupName);
        Assert.Equal("sub123", result.Resource.SubscriptionId);
        Assert.Equal("eastus", result.Resource.Location);
        Assert.Equal("Balanced_B0", result.Resource.Sku);
        Assert.Equal("Creating", result.Resource.Status);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis",
            "eastus",
            "Balanced_B0",
            false,
            false,
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_PreservesIdentityEnabledSerialization(bool enabled)
    {
        Service.CreateResourceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<bool?>(), Arg.Any<bool?>(), Arg.Any<string[]?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new Resource { Identity = new() { SystemAssignedIdentity = new() { Enabled = enabled } } });

        var response = await ExecuteCommandAsync("--subscription", "sub123", "--resource-group", "test-rg",
            "--resource", "test-redis", "--location", "eastus");
        Assert.NotNull(response.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Results.Write(writer);
        }
        using var json = JsonDocument.Parse(stream.ToArray());
        var identity = json.RootElement.GetProperty("resource").GetProperty("identity").GetProperty("systemAssignedIdentity");
        Assert.Equal(enabled, identity.TryGetProperty("enabled", out var enabledValue));
        if (enabled)
        {
            Assert.True(enabledValue.GetBoolean());
        }
        Assert.False(identity.TryGetProperty("tenantId", out _));
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        var expectedError = "Resource group 'test-rg' not found. To mitigate this issue, please refer to the troubleshooting guidelines here at https://aka.ms/azmcp/troubleshooting.";

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            Arg.Any<bool?>(),
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .ThrowsAsync(new Exception("Resource group 'test-rg' not found"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis",
            "--location", "eastus",
            "--sku", "Balanced_B0");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Equal(expectedError, response.Message);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            Arg.Any<bool?>(),
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CreatesResource_WithModules()
    {
        // Arrange
        var expectedResource = new Resource
        {
            Name = "test-redis-with-modules",
            Type = "AzureManagedRedis",
            ResourceGroupName = "test-rg",
            SubscriptionId = "sub123",
            Location = "eastus",
            Sku = "Balanced_B0",
            Status = "Creating"
        };

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-with-modules",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            Arg.Any<bool?>(),
            Arg.Is<string[]>(modules =>
            modules != null &&
                modules.Length == 2 &&
                modules.Contains("RedisBloom") &&
                modules.Contains("RedisJSON")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .Returns(expectedResource);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis-with-modules",
            "--location", "eastus",
            "--sku", "Balanced_B0",
            "--modules", "RedisBloom", "RedisJSON");

        // Assert
        var result = ValidateAndDeserializeResponse(response, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.Equal("test-redis-with-modules", result.Resource.Name);
        Assert.Equal("Creating", result.Resource.Status);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-with-modules",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            Arg.Any<bool?>(),
            Arg.Is<string[]>(modules =>
                modules != null &&
                modules.Length == 2 &&
                modules.Contains("RedisBloom") &&
                modules.Contains("RedisJSON")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CreatesResource_WithAccessKeyAuthenticationEnabled()
    {
        // Arrange
        var expectedResource = new Resource
        {
            Name = "test-redis-with-keys",
            Type = "AzureManagedRedis",
            ResourceGroupName = "test-rg",
            SubscriptionId = "sub123",
            Location = "eastus",
            Sku = "Balanced_B0",
            Status = "Creating"
        };

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-with-keys",
            "eastus",
            "Balanced_B0",
            true,
            Arg.Any<bool?>(),
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .Returns(expectedResource);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis-with-keys",
            "--location", "eastus",
            "--sku", "Balanced_B0",
            "--access-keys-authentication", "true");

        // Assert
        var result = ValidateAndDeserializeResponse(response, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.Equal("test-redis-with-keys", result.Resource.Name);
        Assert.Equal("Creating", result.Resource.Status);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-with-keys",
            "eastus",
            "Balanced_B0",
            true,
            Arg.Any<bool?>(),
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CreatesResource_WithPublicNetworkAccessEnabled()
    {
        // Arrange
        var expectedResource = new Resource
        {
            Name = "test-redis-public",
            Type = "AzureManagedRedis",
            ResourceGroupName = "test-rg",
            SubscriptionId = "sub123",
            Location = "eastus",
            Sku = "Balanced_B0",
            Status = "Creating"
        };

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-public",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            true,
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .Returns(expectedResource);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis-public",
            "--location", "eastus",
            "--sku", "Balanced_B0",
            "--public-network-access", "true");

        // Assert
        var result = ValidateAndDeserializeResponse(response, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.Equal("test-redis-public", result.Resource.Name);
        Assert.Equal("Creating", result.Resource.Status);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-public",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            true,
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CreatesResource_WithAllOptionalParameters()
    {
        // Arrange
        var expectedResource = new Resource
        {
            Name = "test-redis-full",
            Type = "AzureManagedRedis",
            ResourceGroupName = "test-rg",
            SubscriptionId = "sub123",
            Location = "eastus",
            Sku = "Balanced_B0",
            Status = "Creating"
        };

        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-full",
            "eastus",
            "Balanced_B0",
            true,
            Arg.Any<bool?>(),
            Arg.Is<string[]>(modules =>
                modules != null &&
                modules.Length == 1 &&
                modules.Contains("RedisJSON")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .Returns(expectedResource);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis-full",
            "--location", "eastus",
            "--sku", "Balanced_B0",
            "--access-keys-authentication", "true",
            "--modules", "RedisJSON");

        // Assert
        var result = ValidateAndDeserializeResponse(response, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.Equal("test-redis-full", result.Resource.Name);
        Assert.Equal("Creating", result.Resource.Status);

        await Service.Received(1).CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis-full",
            "eastus",
            "Balanced_B0",
            true,
            Arg.Any<bool?>(),
            Arg.Is<string[]>(modules =>
                modules != null &&
                modules.Length == 1 &&
                modules.Contains("RedisJSON")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFound_WhenResourceGroupNotFound()
    {
        // Arrange
        Service.CreateResourceAsync(
            "sub123",
            "test-rg",
            "test-redis",
            "eastus",
            "Balanced_B0",
            Arg.Any<bool?>(),
            Arg.Any<bool?>(),
            Arg.Any<string[]?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
        .ThrowsAsync(new KeyNotFoundException("Resource group 'test-rg' not found in subscription 'sub123'"));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "test-rg",
            "--resource", "test-redis",
            "--location", "eastus",
            "--sku", "Balanced_B0");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NotFound, response.Status);
    }
}
