// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Core.Areas.Group.Commands;
using Azure.Mcp.Core.Options;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Azure.Mcp.Core.Tests.Services.Azure.Subscription;

public class SubscriptionResolverTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("default")]
    [InlineData("<subscription>")]
    [InlineData("\"<subscription>\"")]
    public void HttpResolver_SkipsHostDefaultsAndRequiresExplicitSubscription(string? subscription)
    {
        var configuration = OptionsFactory.Create(new ServerRuntimeConfiguration { Transport = "http" });
        var resolver = new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration));

        Assert.Equal("explicit-subscription", resolver.ResolveSubscription("explicit-subscription"));
        Assert.Null(resolver.GetProfileSubscriptionId());
        Assert.Null(resolver.GetEnvironmentSubscriptionId());
        Assert.Null(resolver.GetDefaultSubscriptionId());
        var exception = Assert.Throws<CommandValidationException>(() => resolver.ResolveSubscription(subscription));
        Assert.Contains("explicitly", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("default")]
    public void HttpResolver_RejectsImplicitSubscriptionBeforeConsultingHostDefaults(string? subscription)
    {
        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.IsAccessAllowed.Returns(false);
        var environment = Substitute.For<IEnvironmentVariables>();
        var resolver = new SubscriptionResolver(fileSystem, environment);

        Assert.Throws<CommandValidationException>(() => resolver.ResolveSubscription(subscription));
        Assert.Empty(environment.ReceivedCalls());
        fileSystem.DidNotReceive().FileExists(Arg.Any<string>());
        fileSystem.DidNotReceive().ReadAllText(Arg.Any<string>());
        Assert.Equal("explicit-subscription", resolver.ResolveSubscription("'explicit-subscription'"));
        Assert.Empty(environment.ReceivedCalls());
    }

    [Fact]
    public void ResolveSubscription_EmptySubscriptionParameter_ReturnsEnvironmentValue()
    {
        // Arrange
        var subscription = "env-subs";
        var options = BindSubscriptionOption(CreateResolver(null, subscription), "--subscription", "");

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_EmptySubscriptionParameter_ReturnsCliValue()
    {
        // Arrange
        var subscription = "cli-subs";
        var options = BindSubscriptionOption(CreateResolver(subscription, null), "--subscription", "");

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_EmptySubscriptionParameter_PrefersCliOverEnvironmentValue()
    {
        // Arrange
        var environmentSubscription = "env-subs";
        var cliSubscription = "cli-subs";

        var options = BindSubscriptionOption(CreateResolver(cliSubscription, environmentSubscription), "--subscription", "");

        // Act & Assert
        Assert.Equal(cliSubscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_MissingSubscriptionParameter_ReturnsEnvironmentValue()
    {
        // Arrange
        var subscription = "env-subs";

        var options = BindSubscriptionOption(CreateResolver(null, subscription));

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_MissingSubscriptionParameter_ReturnsCliValue()
    {
        // Arrange
        var subscription = "cli-subs";

        var options = BindSubscriptionOption(CreateResolver(subscription, null));

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_MissingSubscriptionParameter_PrefersCliOverEnvironmentValue()
    {
        // Arrange
        var environmentSubscription = "env-subs";
        var cliSubscription = "cli-subs";

        var options = BindSubscriptionOption(CreateResolver(cliSubscription, environmentSubscription));

        // Act & Assert
        Assert.Equal(cliSubscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_ValidSubscriptionParameter_ReturnsParameterValue()
    {
        // Arrange
        var subscription = "param-subs";
        var options = BindSubscriptionOption(CreateResolver("cli-subs", "env-subs"), "--subscription", subscription);

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_ParameterValueContainingSubscription_ReturnsParameterValue()
    {
        // Arrange
        var subscription = "Azure subscription 1";
        var options = BindSubscriptionOption(CreateResolver("cli-subs", "env-subs"), "--subscription", subscription);

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_ParameterValueMatchingKnownPlaceholder_ReturnsEnvironmentValue()
    {
        // Arrange
        var subscription = "env-subs";
        var options = BindSubscriptionOption(CreateResolver(null, subscription), "--subscription", "<subscription_id>");

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_ParameterValueMatchingKnownPlaceholder_ReturnsCliValue()
    {
        // Arrange
        var subscription = "env-subs";
        var options = BindSubscriptionOption(CreateResolver(subscription, null), "--subscription", "<subscription_id>");

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_ParameterValueMatchingKnownPlaceholder_PrefersCliOverEnvironmentValue()
    {
        // Arrange
        var environmentSubscription = "env-subs";
        var cliSubscription = "cli-subs";

        var options = BindSubscriptionOption(CreateResolver(cliSubscription, environmentSubscription), "--subscription", "<subscription_id>");

        // Act & Assert
        Assert.Equal(cliSubscription, options.Subscription);
    }

    [Fact]
    public void ResolveSubscription_NoEnvironmentVariableParameterValueMatchingKnownPlaceholder_ReturnsParameterValue()
    {
        // Arrange
        var subscription = "<subscription_id>";
        var options = BindSubscriptionOption(CreateResolver(null, null), "--subscription", subscription);

        // Act & Assert
        Assert.Equal(subscription, options.Subscription);
    }

    private static ISubscriptionResolver CreateResolver(string? cliSubscription, string? environmentSubscription)
    {
        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.IsAccessAllowed.Returns(true);
        fileSystem.FileExists(Arg.Any<string>()).Returns(true);
        fileSystem.ReadAllText(Arg.Any<string>()).Returns(new JsonObject
        {
            ["subscriptions"] = new JsonArray(new JsonObject
            {
                ["id"] = cliSubscription,
                ["isDefault"] = true
            })
        }.ToJsonString());
        var environment = Substitute.For<IEnvironmentVariables>();
        environment.IsAccessAllowed.Returns(true);
        environment.GetSpecialEnvironmentPath(Environment.SpecialFolder.UserProfile).Returns("test-profile");
        environment.GetEnvironmentVariable("AZURE_SUBSCRIPTION_ID").Returns(environmentSubscription);
        return new SubscriptionResolver(fileSystem, environment);
    }

    private static ISubscriptionOption BindSubscriptionOption(ISubscriptionResolver subscriptionResolver, params string[] args)
    {
        var command = new GroupListCommand(NullLogger<GroupListCommand>.Instance, Substitute.For<IAzureService>(), subscriptionResolver);
        var commandDefinition = command.GetCommand();
        return command.BindOptions(commandDefinition.Parse(args));
    }
}
