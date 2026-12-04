// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.ServiceBus.Commands.Queue;
using Azure.Mcp.Tools.ServiceBus.Services;
using Azure.Messaging.ServiceBus;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ServiceBus.Tests.Queue;

public sealed class QueuePeekCommandTests : CommandUnitTestsBase<QueuePeekCommand, IServiceBusService>
{
    private const string NamespaceName = "test.servicebus.windows.net";

    [Fact]
    public async Task ExecuteAsync_ContinuesAfterShortPageAndStopsOnEmptyPage()
    {
        Service.PeekQueueMessages(NamespaceName, "queue", 5, null, null, Arg.Any<CancellationToken>())
            .Returns([
                ServiceBusModelFactory.ServiceBusReceivedMessage(sequenceNumber: 3),
                ServiceBusModelFactory.ServiceBusReceivedMessage(sequenceNumber: 7),
            ]);
        Service.PeekQueueMessages(NamespaceName, "queue", 5, 8, null, Arg.Any<CancellationToken>())
            .Returns([]);
        string[] args = ["--namespace", NamespaceName, "--queue", "queue", "--max-messages", "5"];

        var firstResponse = await ExecuteCommandAsync(args);
        Assert.Equal(HttpStatusCode.OK, firstResponse.Status);
        var first = JsonSerializer.SerializeToElement(firstResponse.Results);
        Assert.Equal(2, first.GetProperty("messages").GetArrayLength());
        var cursor = first.GetProperty("nextCursor").GetString();
        Assert.NotNull(cursor);

        var lastResponse = await ExecuteCommandAsync([.. args, "--cursor", cursor]);
        Assert.Equal(HttpStatusCode.OK, lastResponse.Status);
        var last = JsonSerializer.SerializeToElement(lastResponse.Results);
        Assert.Empty(last.GetProperty("messages").EnumerateArray());
        Assert.False(last.TryGetProperty("nextCursor", out _));
        await Service.Received(1).PeekQueueMessages(NamespaceName, "queue", 5, 8, null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("9223372036854775808")]
    [InlineData("not-a-position")]
    public async Task ExecuteAsync_RejectsInvalidSequencePosition(string position)
    {
        var cursor = new PaginationCursor(Command.Id, NamespaceName, "queue", null, "1").Encode(position)!;
        var response = await ExecuteCommandAsync("--namespace", NamespaceName, "--queue", "queue", "--cursor", cursor);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--cursor", response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }
}
