// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Speech.Services.Recognizers;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Speech.Tests.Services;

public sealed class FastTranscriptionRecognizerTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task RecognizeAsync_DoesNotLogFilePathOrResponseBody(HttpStatusCode statusCode)
    {
        const string sensitiveBody = "private-customer-transcript";
        var responseBody = statusCode == HttpStatusCode.OK
            ? $$"""{"combinedPhrases":[{"text":"{{sensitiveBody}}"}]}"""
            : sensitiveBody;
        using var handler = new TranscriptionHttpMessageHandler(statusCode, responseBody);
        using var client = new HttpClient(handler);
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(credential);
        azureService.GetClient(Arg.Any<string?>()).Returns(client);
        var logger = Substitute.For<ILogger<FastTranscriptionRecognizer>>();
        var recognizer = new FastTranscriptionRecognizer(azureService, logger);
        var filePath = Path.GetTempFileName();

        try
        {
            var operation = recognizer.RecognizeAsync(
                "https://speech.cognitiveservices.azure.com/", filePath,
                phrases: [sensitiveBody],
                cancellationToken: TestContext.Current.CancellationToken);
            if (statusCode == HttpStatusCode.OK)
            {
                var result = await operation;
                Assert.Equal(sensitiveBody, Assert.Single(result.CombinedPhrases).Text);
            }
            else
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => operation);
            }

            var logCalls = logger.ReceivedCalls()
                .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
                .ToArray();
            Assert.Contains(logCalls, call => call.GetArguments()[0] is LogLevel.Information);
            Assert.All(logCalls, call =>
            {
                var message = call.GetArguments()[2]?.ToString();
                Assert.NotNull(message);
                Assert.DoesNotContain(filePath, message, StringComparison.Ordinal);
                Assert.DoesNotContain(Path.GetFileName(filePath), message, StringComparison.Ordinal);
                Assert.DoesNotContain(sensitiveBody, message, StringComparison.Ordinal);
            });
            if (statusCode != HttpStatusCode.OK)
            {
                var warning = Assert.Single(logCalls, call => call.GetArguments()[0] is LogLevel.Warning);
                Assert.Contains(statusCode.ToString(), warning.GetArguments()[2]?.ToString(), StringComparison.Ordinal);
            }
        }
        finally
        {
            File.Delete(filePath);
        }
    }
}
