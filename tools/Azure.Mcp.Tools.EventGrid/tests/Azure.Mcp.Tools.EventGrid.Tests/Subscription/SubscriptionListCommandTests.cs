// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.EventGrid.Commands;
using Azure.Mcp.Tools.EventGrid.Commands.Subscription;
using Azure.Mcp.Tools.EventGrid.Services;
using Azure.ResourceManager.Models;
using Azure.ResourceManager.Resources.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.EventGrid.Tests.Subscription;

public class SubscriptionListCommandTests : SubscriptionCommandUnitTestsBase<SubscriptionListCommand, IEventGridService>
{
    private readonly IAzureService _azureService;

    public SubscriptionListCommandTests()
    {
        _azureService = AzureServiceTestHelpers.CreateAzureService();

        Services.AddSingleton(_azureService);
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("list", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Fact]
    public void Command_OperationPlane_IsControl()
    {
        Assert.Equal(ToolOperationPlane.Control, Command.Metadata.OperationPlane);
    }

    [Fact]
    public async Task ExecuteAsync_NoParameters_ReturnsSubscriptions()
    {
        // Arrange
        var subscription = "sub123";
        var expectedSubscriptions = new List<Models.EventGridSubscriptionInfo>
        {
            new("subscription1", "Microsoft.EventGrid/eventSubscriptions", "WebHook", "https://example.com/webhook1", "Succeeded", null, null, 30, 1440, "2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z"),
            new("subscription2", "Microsoft.EventGrid/eventSubscriptions", "StorageQueue", "https://storage.queue.core.windows.net/myqueue", "Succeeded", null, null, 10, 720, "2023-01-03T00:00:00Z", "2023-01-04T00:00:00Z")
        };

        Service.GetSubscriptionsAsync(Arg.Is(subscription), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);

        // Act
        var response = await ExecuteCommandAsync("--subscription", subscription);

        // Assert
        var result = ValidateAndDeserializeResponse(response, EventGridJsonContext.Default.SubscriptionListCommandResult);

        Assert.NotNull(result.Subscriptions);
        Assert.Equal(expectedSubscriptions.Count, result.Subscriptions.Count);
        Assert.Equal(expectedSubscriptions.Select(s => s.Name), result.Subscriptions.Select(s => s.Name));
    }

    [Fact]
    public async Task ExecuteAsync_WithTopicNameFilter_FiltersCorrectly()
    {
        // Arrange
        var subscription = "sub123";
        var resourceGroup = "test-rg";
        var topicName = "test-topic";
        var expectedSubscriptions = new List<Models.EventGridSubscriptionInfo>
        {
            new("filtered-subscription", "Microsoft.EventGrid/eventSubscriptions", "WebHook", "https://example.com/webhook", "Succeeded", null, null, 30, 1440, "2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z")
        };

        Service.GetSubscriptionsAsync(Arg.Is(subscription), Arg.Is(resourceGroup), Arg.Is(topicName), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", subscription,
            "--resource-group", resourceGroup,
            "--topic", topicName);

        // Assert
        var result = ValidateAndDeserializeResponse(response, EventGridJsonContext.Default.SubscriptionListCommandResult);

        Assert.NotNull(result.Subscriptions);
        Assert.Single(result.Subscriptions);
        Assert.Equal("filtered-subscription", result.Subscriptions.First().Name);
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_TopicOnly_SearchesAllAccessibleSubscriptions()
    {
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = "http" });
        Services.AddSingleton<ISubscriptionResolver>(
            new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration)));
        _azureService.GetSubscriptions("tenant1", Arg.Any<CancellationToken>())
            .Returns([
                ResourceManagerModelFactory.SubscriptionData(subscriptionId: "sub1", displayName: "First"),
                ResourceManagerModelFactory.SubscriptionData(subscriptionId: "sub2", displayName: "Second")
            ]);
        Service.GetSubscriptionsAsync("sub1", "rg1", "topic1", "eastus", "tenant1", Arg.Any<CancellationToken>())
            .Returns([new("event-sub1", "Microsoft.EventGrid/eventSubscriptions", null, null, null, null, null, null, null, null, null)]);
        Service.GetSubscriptionsAsync("sub2", "rg1", "topic1", "eastus", "tenant1", Arg.Any<CancellationToken>())
            .Returns([new("event-sub2", "Microsoft.EventGrid/eventSubscriptions", null, null, null, null, null, null, null, null, null)]);

        var response = await ExecuteCommandAsync(
            "--topic", "topic1", "--resource-group", "rg1", "--location", "eastus", "--tenant", "tenant1");

        var result = ValidateAndDeserializeResponse(response, EventGridJsonContext.Default.SubscriptionListCommandResult);
        Assert.Equal(["event-sub1", "event-sub2"], result.Subscriptions.Select(subscription => subscription.Name));
        await _azureService.Received(1).GetSubscriptions("tenant1", Arg.Any<CancellationToken>());
        await Service.Received(1).GetSubscriptionsAsync("sub1", "rg1", "topic1", "eastus", "tenant1", Arg.Any<CancellationToken>());
        await Service.Received(1).GetSubscriptionsAsync("sub2", "rg1", "topic1", "eastus", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_TopicWithExplicitSubscription_SearchesOnlyThatSubscription()
    {
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = "http" });
        Services.AddSingleton<ISubscriptionResolver>(
            new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration)));
        Service.GetSubscriptionsAsync("sub1", null, "topic1", null, null, Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync("--topic", "topic1", "--subscription", "sub1");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).GetSubscriptionsAsync("sub1", null, "topic1", null, null, Arg.Any<CancellationToken>());
        await _azureService.DidNotReceiveWithAnyArgs().GetSubscriptions(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_WithoutTopicOrSubscription_ReturnsBadRequest()
    {
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = "http" });
        Services.AddSingleton<ISubscriptionResolver>(
            new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration)));

        var response = await ExecuteCommandAsync("");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--subscription or --topic", response.Message, StringComparison.OrdinalIgnoreCase);
        await _azureService.DidNotReceiveWithAnyArgs().GetSubscriptions(default, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("<subscription>")]
    public async Task ExecuteAsync_HttpMode_TopicWithPlaceholderSubscription_ReturnsBadRequest(string subscription)
    {
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = "http" });
        Services.AddSingleton<ISubscriptionResolver>(
            new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration)));

        var response = await ExecuteCommandAsync("--topic", "topic1", "--subscription", subscription);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("subscription", response.Message, StringComparison.OrdinalIgnoreCase);
        await _azureService.DidNotReceiveWithAnyArgs().GetSubscriptions(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_LocalMode_TopicOnly_UsesDefaultSubscription()
    {
        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.IsAccessAllowed.Returns(true);
        var environment = Substitute.For<IEnvironmentVariables>();
        environment.IsAccessAllowed.Returns(true);
        environment.GetEnvironmentVariable("AZURE_SUBSCRIPTION_ID").Returns("local-sub");
        Services.AddSingleton<ISubscriptionResolver>(new SubscriptionResolver(fileSystem, environment));
        Service.GetSubscriptionsAsync("local-sub", null, "topic1", null, null, Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync("--topic", "topic1");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).GetSubscriptionsAsync("local-sub", null, "topic1", null, null, Arg.Any<CancellationToken>());
        await _azureService.DidNotReceiveWithAnyArgs().GetSubscriptions(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoSubscriptions()
    {
        // Arrange
        var subscription = "sub123";

        Service.GetSubscriptionsAsync(Arg.Is(subscription), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync("--subscription", subscription);

        // Assert
        var result = ValidateAndDeserializeResponse(response, EventGridJsonContext.Default.SubscriptionListCommandResult);

        Assert.Empty(result.Subscriptions);
    }

    [Fact]
    public async Task ExecuteAsync_WithLocationFilter_FiltersCorrectly()
    {
        // Arrange
        var subscription = "sub123";
        var location = "eastus";
        var expectedSubscriptions = new List<Models.EventGridSubscriptionInfo>
        {
            new("location-filtered-subscription", "Microsoft.EventGrid/eventSubscriptions", "WebHook", "https://example.com/webhook", "Succeeded", null, null, 30, 1440, "2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z")
        };

        Service.GetSubscriptionsAsync(Arg.Is(subscription), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Is(location), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);

        // Act
        var response = await ExecuteCommandAsync("--subscription", subscription, "--location", location);

        // Assert
        var result = ValidateAndDeserializeResponse(response, EventGridJsonContext.Default.SubscriptionListCommandResult);

        Assert.NotNull(result.Subscriptions);
        Assert.Single(result.Subscriptions);
        Assert.Equal("location-filtered-subscription", result.Subscriptions.First().Name);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        Service.GetSubscriptionsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_AmbiguousTopicAcrossResourceGroups_ReturnsBadRequest()
    {
        var topicName = "my-topic";
        var ambiguityMessage =
            $"Multiple Event Grid topics named '{topicName}' found in resource groups: rg-prod, rg-dev. Specify a specific --resource-group to disambiguate.";
        var subscriptionId = "sub123";
        var subscriptionGuid = Guid.NewGuid();
        var subscription = ResourceManagerModelFactory.SubscriptionData(
            new ResourceIdentifier($"/subscriptions/{subscriptionGuid}"),
            subscriptionId,
            "Subscription 123",
            subscriptionGuid,
            SubscriptionState.Enabled,
            ResourceManagerModelFactory.SubscriptionPolicies("Public_2014-09-01", "PayAsYouGo_2014-09-01", SpendingLimit.Off),
            authorizationSource: "RoleBased",
            managedByTenants: [],
            tags: new Dictionary<string, string>());

        _azureService.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([subscription]);
        Service.GetSubscriptionsAsync(
                subscriptionId,
                Arg.Any<string?>(),
                topicName,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new ArgumentException(ambiguityMessage));

        var response = await ExecuteCommandAsync("--topic", topicName);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains(ambiguityMessage, response.Message);
    }

    [Theory]
    [InlineData("--subscription sub", true)]
    [InlineData("--subscription sub --topic my-topic", true)]
    [InlineData("--subscription sub --resource-group rg", true)]
    [InlineData("--topic my-topic", true)] // Cross-subscription search - valid with topic alone
    [InlineData("", false)]
    [InlineData("--location eastus", false)]
    [InlineData("--resource-group rg", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        if (shouldSucceed)
        {
            Service.GetSubscriptionsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(
                [
                    new("subscription1", "Microsoft.EventGrid/eventSubscriptions", "WebHook", "https://example.com/webhook1", "Succeeded", null, null, 30, 1440, "2023-01-01T00:00:00Z", "2023-01-02T00:00:00Z")
                ]);

            // Set up subscription service for cross-subscription search scenario
            _azureService.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns([]);
        }

        // Act
        var response = await ExecuteCommandAsync(args);

        // Assert
        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (shouldSucceed)
        {
            Assert.NotNull(response.Results);
        }
        else
        {
            Assert.Contains("required", response.Message.ToLower());
        }
    }
}
