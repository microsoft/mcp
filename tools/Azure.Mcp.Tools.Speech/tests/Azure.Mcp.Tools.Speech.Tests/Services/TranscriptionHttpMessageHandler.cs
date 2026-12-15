// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;

namespace Azure.Mcp.Tools.Speech.Tests.Services;

internal sealed class TranscriptionHttpMessageHandler(
    HttpStatusCode statusCode,
    string content,
    Func<Exception?>? exceptionFactory = null) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => exceptionFactory?.Invoke() is { } exception
            ? Task.FromException<HttpResponseMessage>(exception)
            : Task.FromResult(new HttpResponseMessage(statusCode) { Content = new StringContent(content) });
}
