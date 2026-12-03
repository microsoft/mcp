// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net.Sockets;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Services.Http;

public sealed class LoopbackHttpServerTests
{
    [Fact]
    public async Task DisposeAsync_StopsPendingAccept()
    {
        var server = LoopbackHttpServer.Start();

        await server.DisposeAsync();
    }

    [Theory]
    [InlineData(SocketError.OperationAborted, true, true)]
    [InlineData(SocketError.OperationAborted, false, false)]
    [InlineData(SocketError.ConnectionReset, true, false)]
    [InlineData(SocketError.ConnectionReset, false, false)]
    public void IsShutdownSocketError_RequiresCancellationAndOperationAborted(
        SocketError error,
        bool cancellationRequested,
        bool expected)
    {
        Assert.Equal(expected, LoopbackHttpServer.IsShutdownSocketError(error, new CancellationToken(cancellationRequested)));
    }
}
