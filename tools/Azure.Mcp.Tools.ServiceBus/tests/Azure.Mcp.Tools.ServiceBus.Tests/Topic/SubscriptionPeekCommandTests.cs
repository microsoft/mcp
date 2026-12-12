// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.ServiceBus.Commands.Topic;
using Azure.Mcp.Tools.ServiceBus.Services;
using Azure.Messaging.ServiceBus;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ServiceBus.Tests.Topic;

public sealed class SubscriptionPeekCommandTests : CommandUnitTestsBase<SubscriptionPeekCommand, IServiceBusService>
{
    [Fact]
    public async Task ExecuteAsync_BindsCursorToSubscriptionAndDoesNotOverflow()
    {
        const string endpoint = "test.servicebus.windows.net";
        Service.PeekSubscriptionMessages(endpoint, "topic", "subscription", 1, null, null, Arg.Any<CancellationToken>())
            .Returns([ServiceBusModelFactory.ServiceBusReceivedMessage(sequenceNumber: long.MaxValue - 1)]);
        Service.PeekSubscriptionMessages(endpoint, "topic", "subscription", 1, long.MaxValue, null, Arg.Any<CancellationToken>())
            .Returns([ServiceBusModelFactory.ServiceBusReceivedMessage(sequenceNumber: long.MaxValue)]);
        string[] args = ["--namespace", endpoint, "--topic", "topic", "--subscription-name", "subscription"];

        var first = await ExecuteCommandAsync(args);
        Assert.Equal(HttpStatusCode.OK, first.Status);
        var cursor = JsonSerializer.SerializeToElement(first.Results).GetProperty("nextCursor").GetString();
        Assert.NotNull(cursor);

        var last = await ExecuteCommandAsync([.. args, "--cursor", cursor]);
        Assert.Equal(HttpStatusCode.OK, last.Status);
        Assert.False(JsonSerializer.SerializeToElement(last.Results).TryGetProperty("nextCursor", out _));
        await Service.Received(1).PeekSubscriptionMessages(endpoint, "topic", "subscription", 1, long.MaxValue, null, Arg.Any<CancellationToken>());

        Service.ClearReceivedCalls();
        args[5] = "other-subscription";
        var invalid = await ExecuteCommandAsync([.. args, "--cursor", cursor]);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
        Assert.Empty(Service.ReceivedCalls());
    }
}
