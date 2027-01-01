// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tests.Commands;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

public class SubscriptionCommandTests : SubscriptionCommandUnitTestsBase<TestSubscriptionCommand, ITestSubscriptionService>
{
    [Fact]
    public async Task ExecuteAsync_SubscriptionResolverValidationError_ReturnsBadRequest()
    {
        SubscriptionResolver
            .ResolveSubscription(null)
            .Returns(_ => throw new CommandValidationException(
                "A subscription must be provided explicitly when host subscription defaults are unavailable."));

        var response = await ExecuteCommandAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("subscription must be provided explicitly", response.Message, StringComparison.OrdinalIgnoreCase);
    }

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

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ExecuteAsync("env-subs", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_WithBothOptionAndEnvironmentVariable_PrefersOption()
    {
        SubscriptionResolver.ResolveSubscription(null).Returns("env-subs");

        var response = await ExecuteCommandAsync("--subscription", "option-subs");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ExecuteAsync("option-subs", TestContext.Current.CancellationToken);
        await Service.DidNotReceive().ExecuteAsync("env-subs", Arg.Any<CancellationToken>());
    }
}
