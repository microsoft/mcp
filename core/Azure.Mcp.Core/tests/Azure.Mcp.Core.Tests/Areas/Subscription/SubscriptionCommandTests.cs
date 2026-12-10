// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tests.Commands;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

public class SubscriptionCommandTests : SubscriptionCommandUnitTestsBase<TestSubscriptionCommand, ITestSubscriptionService>
{
    [Fact]
    public void Validate_WithEnvironmentVariableOnly_PassesValidation()
    {
        SubscriptionResolver.ResolveSubscription(Arg.Any<string?>()).Returns("env-subs");

        var parseResult = CommandDefinition.Parse([]);

        Assert.Empty(parseResult.Errors);
    }

    [Fact]
    public async Task ExecuteAsync_WithEnvironmentVariableOnly_CallsServiceWithCorrectSubscription()
    {
        SubscriptionResolver.ResolveSubscription(Arg.Any<string?>()).Returns("env-subs");

        var response = await ExecuteCommandAsync();

        Assert.Equal(System.Net.HttpStatusCode.OK, response.Status);
        await Service.Received(1).ExecuteAsync("env-subs", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_WithBothOptionAndEnvironmentVariable_PrefersOption()
    {
        SubscriptionResolver.ResolveSubscription(null).Returns("env-subs");

        var response = await ExecuteCommandAsync("--subscription", "option-subs");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.Status);
        await Service.Received(1).ExecuteAsync("option-subs", TestContext.Current.CancellationToken);
        await Service.DidNotReceive().ExecuteAsync("env-subs", Arg.Any<CancellationToken>());
    }
}
